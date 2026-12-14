-- =============================================================================
-- GemeindeApp — Performance Optimization: Chat RPCs, RLS InitPlan, Indexes
-- =============================================================================

-- -----------------------------------------------------------------------------
-- 1. Optimize RLS Helper Functions with (select auth.uid())
-- -----------------------------------------------------------------------------
create or replace function public.is_approved_member()
returns boolean
language sql
stable
security definer
set search_path = public
as $$
    select exists (
        select 1
        from public.profiles p
        where p.id = (select auth.uid())
          and p.is_active = true
          and p.approval_status = 'Approved'
    );
$$;

create or replace function public.has_parish_role(target_role text)
returns boolean
language sql
stable
security definer
set search_path = public
as $$
    select exists (
        select 1
        from public.profiles p
        where p.id = (select auth.uid())
          and p.is_active = true
          and p.approval_status = 'Approved'
          and target_role = any(p.roles)
    );
$$;

create or replace function public.is_group_member(target_group_id bigint)
returns boolean
language sql
stable
security definer
set search_path = public
as $$
    select public.has_parish_role('Admin')
        or exists (
            select 1
            from public.group_memberships gm
            where gm.group_id = target_group_id
              and gm.user_id = (select auth.uid())
              and gm.status = 'Active'
        );
$$;

create or replace function public.is_group_leader(target_group_id bigint)
returns boolean
language sql
stable
security definer
set search_path = public
as $$
    select public.has_parish_role('Admin')
        or exists (
            select 1
            from public.group_memberships gm
            where gm.group_id = target_group_id
              and gm.user_id = (select auth.uid())
              and gm.status = 'Active'
              and gm.role = 'Leader'
        );
$$;

-- Trigger-only function should not be directly callable over RPC
revoke execute on function public.handle_new_user() from public, anon, authenticated;

-- -----------------------------------------------------------------------------
-- 2. Single-Query Security-Invoker Chat RPCs (Eliminates N+1 channel loops)
-- -----------------------------------------------------------------------------
create or replace function public.get_total_unread_chat_count()
returns integer
language sql
stable
security invoker
set search_path = public
as $$
    select coalesce(count(*)::integer, 0)
    from public.chat_messages m
    join public.chat_channels c on c.id = m.channel_id
    left join public.chat_read_receipts r
        on r.channel_id = m.channel_id
       and r.user_id = (select auth.uid())
    where m.sender_user_id <> (select auth.uid())
      and m.sent_at > coalesce(r.last_read_at, '1970-01-01T00:00:00Z'::timestamptz);
$$;

create or replace function public.get_chat_channel_summaries()
returns table (
    id bigint,
    slug text,
    name text,
    topic text,
    group_id bigint,
    is_direct_message boolean,
    participant_one_id uuid,
    participant_two_id uuid,
    created_at timestamptz,
    partner_display_name text,
    unread_count integer,
    last_message_id bigint,
    last_message_sender_user_id uuid,
    last_message_sender_display_name text,
    last_message_content text,
    last_message_sent_at timestamptz
)
language sql
stable
security invoker
set search_path = public
as $$
    select
        c.id,
        c.slug,
        c.name,
        c.topic,
        c.group_id,
        c.is_direct_message,
        c.participant_one_id,
        c.participant_two_id,
        c.created_at,
        partner.display_name as partner_display_name,
        coalesce(u.unread_count, 0) as unread_count,
        lm.id as last_message_id,
        lm.sender_user_id as last_message_sender_user_id,
        lm.sender_display_name as last_message_sender_display_name,
        lm.content as last_message_content,
        lm.sent_at as last_message_sent_at
    from public.chat_channels c
    left join public.chat_read_receipts r
        on r.channel_id = c.id
       and r.user_id = (select auth.uid())
    left join public.profiles partner
        on c.is_direct_message = true
       and partner.id = case
           when c.participant_one_id = (select auth.uid()) then c.participant_two_id
           else c.participant_one_id
       end
    left join lateral (
        select count(*)::integer as unread_count
        from public.chat_messages m
        where m.channel_id = c.id
          and m.sender_user_id <> (select auth.uid())
          and m.sent_at > coalesce(r.last_read_at, '1970-01-01T00:00:00Z'::timestamptz)
    ) u on true
    left join lateral (
        select
            m.id,
            m.sender_user_id,
            coalesce(p.display_name, 'Mitglied') as sender_display_name,
            m.content,
            m.sent_at
        from public.chat_messages m
        left join public.profiles p on p.id = m.sender_user_id
        where m.channel_id = c.id
        order by m.sent_at desc
        limit 1
    ) lm on true
    order by c.name asc;
$$;

revoke all on function public.get_total_unread_chat_count() from public, anon;
grant execute on function public.get_total_unread_chat_count() to authenticated;

revoke all on function public.get_chat_channel_summaries() from public, anon;
grant execute on function public.get_chat_channel_summaries() to authenticated;

-- -----------------------------------------------------------------------------
-- 3. Fix RLS InitPlan & Multiple Permissive Policies
-- -----------------------------------------------------------------------------

-- Profiles
drop policy if exists "profiles_select_self_or_approved" on public.profiles;
create policy "profiles_select_self_or_approved"
on public.profiles for select to authenticated
using (
    id = (select auth.uid())
    or public.is_approved_member()
);

drop policy if exists "profiles_update_self_or_admin_or_approver" on public.profiles;
create policy "profiles_update_self_or_admin_or_approver"
on public.profiles for update to authenticated
using (
    id = (select auth.uid())
    or public.has_parish_role('Admin')
    or public.has_parish_role('Kirchenvorstand')
    or public.has_parish_role('Mitarbeiter')
);

-- Group Memberships
drop policy if exists "memberships_insert_self_or_leader" on public.group_memberships;
create policy "memberships_insert_self_or_leader"
on public.group_memberships for insert to authenticated
with check (
    public.is_approved_member()
    and (user_id = (select auth.uid()) or public.is_group_leader(group_id))
);

drop policy if exists "memberships_delete_self_or_leader" on public.group_memberships;
create policy "memberships_delete_self_or_leader"
on public.group_memberships for delete to authenticated
using (user_id = (select auth.uid()) or public.is_group_leader(group_id));

-- Worship Services (split write policy so SELECT has only one policy)
drop policy if exists "worship_manage_planner_or_admin" on public.worship_services;
create policy "worship_insert_planner_or_admin"
on public.worship_services for insert to authenticated
with check (public.has_parish_role('Admin') or public.has_parish_role('GottesdienstPlaner'));

create policy "worship_update_planner_or_admin"
on public.worship_services for update to authenticated
using (public.has_parish_role('Admin') or public.has_parish_role('GottesdienstPlaner'))
with check (public.has_parish_role('Admin') or public.has_parish_role('GottesdienstPlaner'));

create policy "worship_delete_planner_or_admin"
on public.worship_services for delete to authenticated
using (public.has_parish_role('Admin') or public.has_parish_role('GottesdienstPlaner'));

-- Service Assignments
drop policy if exists "assignments_update_planner_or_self_signup" on public.service_assignments;
create policy "assignments_update_planner_or_self_signup"
on public.service_assignments for update to authenticated
using (
    public.has_parish_role('Admin')
    or public.has_parish_role('GottesdienstPlaner')
    or (public.is_approved_member() and allow_self_signup = true and (assigned_user_id is null or assigned_user_id = (select auth.uid())))
);

-- Calendar Events & RSVPs (split write policies so SELECT has only one policy)
drop policy if exists "calendar_write_admin_or_group_leader" on public.calendar_events;
create policy "calendar_insert_admin_or_group_leader"
on public.calendar_events for insert to authenticated
with check (
    public.has_parish_role('Admin')
    or (group_id is not null and public.is_group_leader(group_id))
);

create policy "calendar_update_admin_or_group_leader"
on public.calendar_events for update to authenticated
using (
    public.has_parish_role('Admin')
    or (group_id is not null and public.is_group_leader(group_id))
)
with check (
    public.has_parish_role('Admin')
    or (group_id is not null and public.is_group_leader(group_id))
);

create policy "calendar_delete_admin_or_group_leader"
on public.calendar_events for delete to authenticated
using (
    public.has_parish_role('Admin')
    or (group_id is not null and public.is_group_leader(group_id))
);

drop policy if exists "rsvps_write_self" on public.event_rsvps;
create policy "rsvps_insert_self"
on public.event_rsvps for insert to authenticated
with check (public.is_approved_member() and user_id = (select auth.uid()));

create policy "rsvps_update_self"
on public.event_rsvps for update to authenticated
using (public.is_approved_member() and user_id = (select auth.uid()))
with check (public.is_approved_member() and user_id = (select auth.uid()));

create policy "rsvps_delete_self"
on public.event_rsvps for delete to authenticated
using (public.is_approved_member() and user_id = (select auth.uid()));

-- Wiki Pages (split write policy so SELECT has only one policy)
drop policy if exists "wiki_write_isolated" on public.wiki_pages;
create policy "wiki_insert_isolated"
on public.wiki_pages for insert to authenticated
with check (
    public.is_approved_member()
    and (
        public.has_parish_role('Admin')
        or (is_kirchenvorstand_only = true and public.has_parish_role('Kirchenvorstand'))
        or (is_kirchenvorstand_only = false and (group_id is null or public.is_group_member(group_id)))
    )
);

create policy "wiki_update_isolated"
on public.wiki_pages for update to authenticated
using (
    public.is_approved_member()
    and (
        public.has_parish_role('Admin')
        or (is_kirchenvorstand_only = true and public.has_parish_role('Kirchenvorstand'))
        or (is_kirchenvorstand_only = false and (group_id is null or public.is_group_member(group_id)))
    )
)
with check (
    public.is_approved_member()
    and (
        public.has_parish_role('Admin')
        or (is_kirchenvorstand_only = true and public.has_parish_role('Kirchenvorstand'))
        or (is_kirchenvorstand_only = false and (group_id is null or public.is_group_member(group_id)))
    )
);

create policy "wiki_delete_isolated"
on public.wiki_pages for delete to authenticated
using (
    public.is_approved_member()
    and (
        public.has_parish_role('Admin')
        or (is_kirchenvorstand_only = true and public.has_parish_role('Kirchenvorstand'))
        or (is_kirchenvorstand_only = false and (group_id is null or public.is_group_member(group_id)))
    )
);

-- Chat Channels, Messages, Read Receipts
drop policy if exists "chat_channels_select_isolated" on public.chat_channels;
create policy "chat_channels_select_isolated"
on public.chat_channels for select to authenticated
using (
    public.is_approved_member()
    and (
        (is_direct_message = false and group_id is null)
        or (group_id is not null and public.is_group_member(group_id))
        or (is_direct_message = true and (participant_one_id = (select auth.uid()) or participant_two_id = (select auth.uid())))
    )
);

drop policy if exists "chat_channels_insert_dm_or_admin" on public.chat_channels;
create policy "chat_channels_insert_dm_or_admin"
on public.chat_channels for insert to authenticated
with check (
    public.is_approved_member()
    and (
        public.has_parish_role('Admin')
        or (is_direct_message = true and (participant_one_id = (select auth.uid()) or participant_two_id = (select auth.uid())))
    )
);

drop policy if exists "chat_messages_isolated" on public.chat_messages;
create policy "chat_messages_isolated"
on public.chat_messages for select to authenticated
using (
    exists (
        select 1 from public.chat_channels ch
        where ch.id = channel_id
          and public.is_approved_member()
          and (
              (ch.is_direct_message = false and ch.group_id is null)
              or (ch.group_id is not null and public.is_group_member(ch.group_id))
              or (ch.is_direct_message = true and (ch.participant_one_id = (select auth.uid()) or ch.participant_two_id = (select auth.uid())))
          )
    )
);

drop policy if exists "chat_messages_insert_isolated" on public.chat_messages;
create policy "chat_messages_insert_isolated"
on public.chat_messages for insert to authenticated
with check (
    sender_user_id = (select auth.uid())
    and exists (
        select 1 from public.chat_channels ch
        where ch.id = channel_id
          and public.is_approved_member()
          and (
              (ch.is_direct_message = false and ch.group_id is null)
              or (ch.group_id is not null and public.is_group_member(ch.group_id))
              or (ch.is_direct_message = true and (ch.participant_one_id = (select auth.uid()) or ch.participant_two_id = (select auth.uid())))
          )
    )
);

drop policy if exists "chat_receipts_self" on public.chat_read_receipts;
create policy "chat_receipts_self"
on public.chat_read_receipts for all to authenticated
using (public.is_approved_member() and user_id = (select auth.uid()))
with check (public.is_approved_member() and user_id = (select auth.uid()));

-- Support Tickets, Comments, Checklist, Settings
drop policy if exists "tickets_select_isolated" on public.support_tickets;
create policy "tickets_select_isolated"
on public.support_tickets for select to authenticated
using (
    public.is_approved_member()
    and (
        is_private = false
        or public.has_parish_role('Admin')
        or created_by_user_id = (select auth.uid())
        or assigned_to_user_id = (select auth.uid())
        or (assigned_to_group_id is not null and public.is_group_member(assigned_to_group_id))
    )
);

drop policy if exists "tickets_insert_approved" on public.support_tickets;
create policy "tickets_insert_approved"
on public.support_tickets for insert to authenticated
with check (public.is_approved_member() and created_by_user_id = (select auth.uid()));

drop policy if exists "tickets_update_involved_or_admin" on public.support_tickets;
create policy "tickets_update_involved_or_admin"
on public.support_tickets for update to authenticated
using (
    public.is_approved_member()
    and (
        public.has_parish_role('Admin')
        or created_by_user_id = (select auth.uid())
        or assigned_to_user_id = (select auth.uid())
        or (assigned_to_group_id is not null and public.is_group_member(assigned_to_group_id))
    )
);

drop policy if exists "ticket_comments_isolated" on public.ticket_comments;
create policy "ticket_comments_isolated"
on public.ticket_comments for all to authenticated
using (
    exists (
        select 1 from public.support_tickets t
        where t.id = ticket_id
          and public.is_approved_member()
          and (
              t.is_private = false
              or public.has_parish_role('Admin')
              or t.created_by_user_id = (select auth.uid())
              or t.assigned_to_user_id = (select auth.uid())
              or (t.assigned_to_group_id is not null and public.is_group_member(t.assigned_to_group_id))
          )
    )
);

drop policy if exists "ticket_checklist_isolated" on public.ticket_checklist_items;
create policy "ticket_checklist_isolated"
on public.ticket_checklist_items for all to authenticated
using (
    exists (
        select 1 from public.support_tickets t
        where t.id = ticket_id
          and public.is_approved_member()
          and (
              t.is_private = false
              or public.has_parish_role('Admin')
              or t.created_by_user_id = (select auth.uid())
              or t.assigned_to_user_id = (select auth.uid())
              or (t.assigned_to_group_id is not null and public.is_group_member(t.assigned_to_group_id))
          )
    )
);

drop policy if exists "ticket_settings_write_admin" on public.ticket_settings;
create policy "ticket_settings_insert_admin"
on public.ticket_settings for insert to authenticated
with check (public.has_parish_role('Admin'));

create policy "ticket_settings_update_admin"
on public.ticket_settings for update to authenticated
using (public.has_parish_role('Admin'))
with check (public.has_parish_role('Admin'));

create policy "ticket_settings_delete_admin"
on public.ticket_settings for delete to authenticated
using (public.has_parish_role('Admin'));

-- User Onboarding States
drop policy if exists "onboarding_self" on public.user_onboarding_states;
create policy "onboarding_self"
on public.user_onboarding_states for all to authenticated
using (user_id = (select auth.uid()))
with check (user_id = (select auth.uid()));

-- -----------------------------------------------------------------------------
-- 4. Covering Indexes for Hot Queries & Foreign Keys
-- -----------------------------------------------------------------------------
create index if not exists idx_chat_read_receipts_user_channel on public.chat_read_receipts(user_id, channel_id);
create index if not exists idx_group_memberships_user_status on public.group_memberships(user_id, status);
create index if not exists idx_calendar_events_group_id on public.calendar_events(group_id);
create index if not exists idx_event_rsvps_user_id on public.event_rsvps(user_id);
create index if not exists idx_wiki_pages_group_id on public.wiki_pages(group_id);
create index if not exists idx_wiki_buffet_items_wiki_page_id on public.wiki_buffet_items(wiki_page_id);
create index if not exists idx_wiki_revisions_wiki_page_id on public.wiki_revisions(wiki_page_id);
create index if not exists idx_chat_channels_group_id on public.chat_channels(group_id);
create index if not exists idx_chat_channels_participants on public.chat_channels(participant_one_id, participant_two_id);
create index if not exists idx_chat_messages_sender_user_id on public.chat_messages(sender_user_id);
create index if not exists idx_support_tickets_created_by on public.support_tickets(created_by_user_id);
create index if not exists idx_support_tickets_assigned_user on public.support_tickets(assigned_to_user_id);
create index if not exists idx_support_tickets_assigned_group on public.support_tickets(assigned_to_group_id);
create index if not exists idx_ticket_comments_ticket_id on public.ticket_comments(ticket_id);
create index if not exists idx_ticket_checklist_items_ticket_id on public.ticket_checklist_items(ticket_id);
create index if not exists idx_council_protocol_revisions_meeting_id on public.council_protocol_revisions(council_meeting_id);
create index if not exists idx_service_assignments_user_id on public.service_assignments(assigned_user_id);
create index if not exists idx_service_assignments_group_id on public.service_assignments(assigned_group_id);
