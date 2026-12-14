import {
  buildUserContext,
  canAccessChatChannel,
  canViewTicket,
  canViewWikiPage,
} from "@/lib/auth/permissions";
import {
  addDaysToDateOnly,
  expandCalendarEvent,
  occurrenceFromWorshipService,
} from "@/lib/calendar/recurrence";
import {
  CreateGroupInput,
  CreateTicketInput,
  DashboardSnapshot,
  MembershipResult,
  ParishStore,
  SaveCalendarEventInput,
  SaveCouncilMeetingInput,
  SaveWikiPageInput,
  SaveWorshipServiceInput,
} from "@/lib/data/types";
import { createSupabaseAdminClient, createSupabaseServerClient } from "@/lib/supabase/server";
import {
  AppRole,
  CalendarEvent,
  ChatChannel,
  ChatChannelSummary,
  ChatMessage,
  CouncilMeeting,
  CouncilTaskType,
  CurrentUserContext,
  GroupMemberRole,
  OutboxEmail,
  ParishGroupWithMembers,
  RsvpStatus,
  ServiceAssignment,
  SupportTicket,
  TicketPriority,
  TicketSettings,
  TicketStatus,
  UserInvitation,
  UserOnboardingState,
  UserProfile,
  WikiPage,
  WorshipService,
} from "@/lib/types";

function mapProfile(row: Record<string, unknown>): UserProfile {
  return {
    id: String(row.id),
    email: String(row.email ?? ""),
    displayName: String(row.display_name ?? ""),
    phoneNumber: (row.phone_number as string | null) ?? null,
    phoneVisibleToMembers: Boolean(row.phone_visible_to_members),
    bio: (row.bio as string | null) ?? null,
    receiveTicketCommentEmails: Boolean(row.receive_ticket_comment_emails ?? true),
    isActive: Boolean(row.is_active ?? true),
    approvalStatus: (row.approval_status as UserProfile["approvalStatus"]) ?? "Pending",
    registrationInterests: Array.isArray(row.registration_interests)
      ? (row.registration_interests as string[])
      : [],
    registrationNote: (row.registration_note as string | null) ?? null,
    approvedAt: (row.approved_at as string | null) ?? null,
    approvedByUserId: (row.approved_by_user_id as string | null) ?? null,
    roles: Array.isArray(row.roles) ? (row.roles as AppRole[]) : ["Benutzer"],
    createdAt: String(row.created_at ?? new Date().toISOString()),
  };
}

function slugify(input: string): string {
  return (
    input
      .toLowerCase()
      .replace(/ä/g, "ae")
      .replace(/ö/g, "oe")
      .replace(/ü/g, "ue")
      .replace(/ß/g, "ss")
      .replace(/[^a-z0-9]+/g, "-")
      .replace(/^-+|-+$/g, "") || "seite"
  );
}

export class SupabaseParishStore implements ParishStore {
  private requestCache = new Map<string, Promise<unknown>>();

  private cached<T>(key: string, loader: () => Promise<T>): Promise<T> {
    const existing = this.requestCache.get(key) as Promise<T> | undefined;
    if (existing) return existing;
    const promise = loader().catch((err) => {
      this.requestCache.delete(key);
      throw err;
    });
    this.requestCache.set(key, promise);
    return promise;
  }

  private clearRequestCache(): void {
    this.requestCache.clear();
  }

  private async client() {
    return this.cached("client", () => createSupabaseServerClient());
  }

  private async getActiveGroupIds(userId: string): Promise<Set<number>> {
    return this.cached(`activeGroupIds:${userId}`, async () => {
      const sb = await this.client();
      const { data } = await sb
        .from("group_memberships")
        .select("group_id")
        .eq("user_id", userId)
        .eq("status", "Active");
      return new Set((data ?? []).map((r) => Number(r.group_id)));
    });
  }

  private async isGroupLeader(groupId: number, user: CurrentUserContext): Promise<boolean> {
    if (user.isAdmin) return true;
    const sb = await this.client();
    const { data } = await sb
      .from("group_memberships")
      .select("id")
      .eq("group_id", groupId)
      .eq("user_id", user.userId)
      .eq("status", "Active")
      .eq("role", "Leader")
      .maybeSingle();
    return Boolean(data);
  }

  async getCurrentUser(): Promise<CurrentUserContext | null> {
    return this.cached("currentUser", async () => {
      const sb = await this.client();
      const { data: claimsData } = await sb.auth.getClaims();
      const userId =
        typeof claimsData?.claims?.sub === "string" ? claimsData.claims.sub : null;
      if (!userId) return null;

      const { data: profileRow } = await sb
        .from("profiles")
        .select("*")
        .eq("id", userId)
        .maybeSingle();

      if (!profileRow) return null;
      const profile = mapProfile(profileRow);
      if (!profile.isActive || profile.approvalStatus !== "Approved") {
        return null;
      }
      return buildUserContext(profile);
    });
  }

  async getProfileById(userId: string): Promise<UserProfile | null> {
    const sb = await this.client();
    const { data } = await sb.from("profiles").select("*").eq("id", userId).maybeSingle();
    return data ? mapProfile(data) : null;
  }

  async getApprovedProfiles(): Promise<UserProfile[]> {
    return this.cached("approvedProfiles", async () => {
      const sb = await this.client();
      const { data } = await sb
        .from("profiles")
        .select("*")
        .eq("is_active", true)
        .eq("approval_status", "Approved")
        .order("display_name");
      return (data ?? []).map(mapProfile);
    });
  }

  async getAllProfilesForAdmin(): Promise<UserProfile[]> {
    const sb = await this.client();
    const { data } = await sb.from("profiles").select("*").order("display_name");
    return (data ?? []).map(mapProfile);
  }

  async getRegistrationRequests(): Promise<UserProfile[]> {
    const sb = await this.client();
    const { data } = await sb
      .from("profiles")
      .select("*")
      .in("approval_status", ["Pending", "Rejected"])
      .order("created_at", { ascending: false });
    return (data ?? []).map(mapProfile);
  }

  async getPendingRegistrationsCount(): Promise<number> {
    return this.cached("pendingRegistrationsCount", async () => {
      const sb = await this.client();
      const { count } = await sb
        .from("profiles")
        .select("id", { count: "exact", head: true })
        .eq("is_active", true)
        .eq("approval_status", "Pending");
      return count ?? 0;
    });
  }

  async approveRegistration(targetUserId: string, approverUserId: string): Promise<void> {
    const sb = await this.client();
    const { error } = await sb
      .from("profiles")
      .update({
        approval_status: "Approved",
        approved_at: new Date().toISOString(),
        approved_by_user_id: approverUserId,
      })
      .eq("id", targetUserId);
    if (error) throw new Error(error.message);
  }

  async rejectRegistration(targetUserId: string, approverUserId: string): Promise<void> {
    const sb = await this.client();
    const { error } = await sb
      .from("profiles")
      .update({
        approval_status: "Rejected",
        approved_at: new Date().toISOString(),
        approved_by_user_id: approverUserId,
      })
      .eq("id", targetUserId);
    if (error) throw new Error(error.message);
  }

  async updateOwnProfile(
    userId: string,
    patch: {
      displayName: string;
      phoneNumber?: string | null;
      phoneVisibleToMembers: boolean;
      bio?: string | null;
      receiveTicketCommentEmails: boolean;
    }
  ): Promise<void> {
    const sb = await this.client();
    const { error } = await sb
      .from("profiles")
      .update({
        display_name: patch.displayName.trim(),
        phone_number: patch.phoneNumber?.trim() || null,
        phone_visible_to_members: patch.phoneVisibleToMembers,
        bio: patch.bio?.trim() || null,
        receive_ticket_comment_emails: patch.receiveTicketCommentEmails,
      })
      .eq("id", userId);
    if (error) throw new Error(error.message);
  }

  async updateUserAdmin(
    targetUserId: string,
    patch: { roles: AppRole[]; isActive: boolean }
  ): Promise<void> {
    const sb = await this.client();
    const { error } = await sb
      .from("profiles")
      .update({
        roles: patch.roles.length > 0 ? patch.roles : ["Benutzer"],
        is_active: patch.isActive,
      })
      .eq("id", targetUserId);
    if (error) throw new Error(error.message);
  }

  async getDashboardSnapshot(user: CurrentUserContext): Promise<DashboardSnapshot> {
    const today = new Date().toISOString().slice(0, 10);
    const rangeEnd = addDaysToDateOnly(today, 30);

    const [
      services,
      calendarEvents,
      allGroups,
      wikiPages,
      tickets,
      activeGroupIds,
      meetings,
      pendingRegistrationsCount,
    ] = await Promise.all([
      this.getWorshipServices(),
      this.getCalendarEventsForUser(user),
      this.getAllGroups(),
      this.getAccessibleWikiPages(user),
      this.getTicketsForUser(user),
      this.getActiveGroupIds(user.userId),
      user.canAccessKirchenvorstand ? this.getCouncilMeetings(user) : Promise.resolve([]),
      user.canApproveRegistrations ? this.getPendingRegistrationsCount() : Promise.resolve(0),
    ]);

    const occurrences = [
      ...calendarEvents.flatMap((ev) => expandCalendarEvent(ev, today, rangeEnd)),
      ...services
        .map((ws) => occurrenceFromWorshipService(ws))
        .filter((occ) => occ.occurrenceDate >= today && occ.occurrenceDate <= rangeEnd),
    ].sort((a, b) => a.startLocal.localeCompare(b.startLocal));

    const upcomingServices = services.filter((s) => s.startLocal.slice(0, 10) >= today);
    const effective = upcomingServices.length > 0 ? upcomingServices : services;
    const nextWorship = effective[0] ?? null;

    const openSlots = effective
      .flatMap((service) =>
        service.assignments
          .filter((a) => a.allowSelfSignup && !a.assignedUserId && !a.assignedGroupId)
          .map((assignment) => ({ service, assignment }))
      )
      .slice(0, 6);

    const myGroups = allGroups.filter((g) => activeGroupIds.has(g.id));
    const buffetPages = wikiPages.filter((p) => p.enableBuffetList);

    const nextCouncilMeeting =
      meetings
        .filter((m) => m.startLocal.slice(0, 10) >= today)
        .sort((a, b) => a.startLocal.localeCompare(b.startLocal))[0] ??
      meetings[0] ??
      null;

    const activeTickets = tickets.filter(
      (t) => t.status !== "Closed" && t.status !== "Rejected"
    );
    const assignedTickets = activeTickets.filter(
      (t) =>
        t.assignedToUserId === user.userId ||
        (t.assignedToGroupId != null && activeGroupIds.has(t.assignedToGroupId))
    );
    const createdTickets = activeTickets.filter(
      (t) => t.createdByUserId === user.userId
    );

    return {
      nextWorship,
      openSlots,
      upcomingOccurrences: occurrences,
      myGroups,
      buffetPages,
      nextCouncilMeeting,
      assignedTickets,
      createdTickets,
      pendingRegistrationsCount,
      unreadChatCount: 0,
    };
  }

  async getWorshipServices(): Promise<WorshipService[]> {
    return this.cached("worshipServices", async () => {
      const sb = await this.client();
      const { data: rows } = await sb
        .from("worship_services")
        .select(
          `*, service_assignments(*, assigned_user:profiles!service_assignments_assigned_user_id_fkey(display_name), assigned_group:parish_groups!service_assignments_assigned_group_id_fkey(name))`
        )
        .order("start_local");

      return (rows ?? []).map((r) => ({
        id: Number(r.id),
        title: String(r.title),
        liturgicalDay: r.liturgical_day ?? null,
        startLocal: String(r.start_local).replace(" ", "T"),
        endLocal: String(r.end_local).replace(" ", "T"),
        location: String(r.location),
        hasCommunion: Boolean(r.has_communion),
        hasBaptism: Boolean(r.has_baptism),
        isFamilyService: Boolean(r.is_family_service),
        hasChurchCoffee: Boolean(r.has_church_coffee),
        specialFeatures: r.special_features ?? null,
        offeringPurpose: r.offering_purpose ?? null,
        internalNotes: r.internal_notes ?? null,
        assignments: Array.isArray(r.service_assignments)
          ? r.service_assignments.map(
              (a: Record<string, unknown>): ServiceAssignment => ({
                id: Number(a.id),
                worshipServiceId: Number(a.worship_service_id),
                roleType: a.role_type as ServiceAssignment["roleType"],
                customRoleTitle: (a.custom_role_title as string | null) ?? null,
                assignedUserId: (a.assigned_user_id as string | null) ?? null,
                assignedUserDisplayName:
                  (a.assigned_user as { display_name?: string } | null)?.display_name ?? null,
                assignedGroupId: a.assigned_group_id ? Number(a.assigned_group_id) : null,
                assignedGroupName:
                  (a.assigned_group as { name?: string } | null)?.name ?? null,
                allowSelfSignup: Boolean(a.allow_self_signup),
                status: a.status as ServiceAssignment["status"],
                notes: (a.notes as string | null) ?? null,
              })
            )
          : [],
      }));
    });
  }

  async saveWorshipService(
    input: SaveWorshipServiceInput,
    user: CurrentUserContext
  ): Promise<WorshipService> {
    if (!user.canPlanWorship) {
      throw new Error("Keine Berechtigung zum Planen von Gottesdiensten.");
    }
    const sb = await this.client();
    const payload = {
      title: input.title.trim(),
      liturgical_day: input.liturgicalDay?.trim() || null,
      start_local: input.startLocal,
      end_local: input.endLocal,
      location: input.location.trim(),
      has_communion: input.hasCommunion,
      has_baptism: input.hasBaptism,
      is_family_service: input.isFamilyService,
      has_church_coffee: input.hasChurchCoffee,
      special_features: input.specialFeatures?.trim() || null,
      offering_purpose: input.offeringPurpose?.trim() || null,
      internal_notes: input.internalNotes?.trim() || null,
    };

    let serviceId = input.id;
    if (serviceId) {
      const { error } = await sb
        .from("worship_services")
        .update(payload)
        .eq("id", serviceId);
      if (error) throw new Error(error.message);
      await sb.from("service_assignments").delete().eq("worship_service_id", serviceId);
    } else {
      const { data, error } = await sb
        .from("worship_services")
        .insert(payload)
        .select("id")
        .single();
      if (error || !data) throw new Error(error?.message || "Fehler beim Speichern.");
      serviceId = Number(data.id);
    }

    if (input.assignments.length > 0) {
      const { error } = await sb.from("service_assignments").insert(
        input.assignments.map((a) => ({
          worship_service_id: serviceId,
          role_type: a.roleType,
          custom_role_title: a.customRoleTitle || null,
          assigned_user_id: a.assignedUserId || null,
          assigned_group_id: a.assignedGroupId || null,
          allow_self_signup: a.allowSelfSignup,
          status: a.assignedUserId || a.assignedGroupId ? "Confirmed" : "Open",
          notes: a.notes || null,
        }))
      );
      if (error) throw new Error(error.message);
    }

    this.clearRequestCache();
    const all = await this.getWorshipServices();
    return all.find((s) => s.id === serviceId)!;
  }

  async deleteWorshipService(serviceId: number, user: CurrentUserContext): Promise<void> {
    if (!user.canPlanWorship) throw new Error("Keine Berechtigung.");
    const sb = await this.client();
    const { error } = await sb.from("worship_services").delete().eq("id", serviceId);
    if (error) throw new Error(error.message);
  }

  async selfSignupWorshipSlot(assignmentId: number, user: CurrentUserContext): Promise<void> {
    const sb = await this.client();
    const { data: slot } = await sb
      .from("service_assignments")
      .select("*")
      .eq("id", assignmentId)
      .maybeSingle();
    if (!slot) throw new Error("Dienst nicht gefunden.");
    if (!slot.allow_self_signup) throw new Error("Selbst-Eintragung nicht aktiviert.");
    if (slot.assigned_user_id && slot.assigned_user_id !== user.userId) {
      throw new Error("Bereits vergeben.");
    }
    const { error } = await sb
      .from("service_assignments")
      .update({ assigned_user_id: user.userId, status: "Assigned" })
      .eq("id", assignmentId);
    if (error) throw new Error(error.message);
  }

  async releaseWorshipSlot(assignmentId: number, user: CurrentUserContext): Promise<void> {
    const sb = await this.client();
    const { data: slot } = await sb
      .from("service_assignments")
      .select("*")
      .eq("id", assignmentId)
      .maybeSingle();
    if (!slot) return;
    if (!user.canPlanWorship && slot.assigned_user_id !== user.userId) {
      throw new Error("Sie können nur Ihren eigenen Dienst freigeben.");
    }
    const { error } = await sb
      .from("service_assignments")
      .update({ assigned_user_id: null, status: "Open" })
      .eq("id", assignmentId);
    if (error) throw new Error(error.message);
  }

  async getCalendarEventsForUser(user: CurrentUserContext): Promise<CalendarEvent[]> {
    return this.cached(`calendarEvents:${user.userId}`, async () => {
      const sb = await this.client();
      const [activeGroupIds, { data }] = await Promise.all([
        this.getActiveGroupIds(user.userId),
        sb
          .from("calendar_events")
          .select("*, group:parish_groups(name), rsvps:event_rsvps(*, user:profiles(display_name))")
          .order("start_local"),
      ]);

      return (data ?? [])
        .filter(
          (ev) =>
            user.isAdmin ||
            ev.is_public_to_parish ||
            (ev.group_id != null && activeGroupIds.has(Number(ev.group_id)))
        )
        .map((ev) => ({
          id: Number(ev.id),
          title: String(ev.title),
          description: ev.description ?? null,
          location: ev.location ?? null,
          startLocal: String(ev.start_local).replace(" ", "T"),
          endLocal: String(ev.end_local).replace(" ", "T"),
          allDay: Boolean(ev.all_day),
          category: ev.category as CalendarEvent["category"],
          groupId: ev.group_id ? Number(ev.group_id) : null,
          groupName: (ev.group as { name?: string } | null)?.name ?? null,
          isPublicToParish: Boolean(ev.is_public_to_parish),
          recurrencePattern: ev.recurrence_pattern as CalendarEvent["recurrencePattern"],
          recurrenceUntil: ev.recurrence_until ?? null,
          cancelledDates: Array.isArray(ev.cancelled_dates) ? ev.cancelled_dates : [],
          createdByUserId: ev.created_by_user_id ?? null,
          rsvps: Array.isArray(ev.rsvps)
            ? ev.rsvps.map((r: Record<string, unknown>) => ({
                id: Number(r.id),
                calendarEventId: Number(r.calendar_event_id),
                occurrenceDate: String(r.occurrence_date),
                userId: String(r.user_id),
                userDisplayName:
                  (r.user as { display_name?: string } | null)?.display_name ?? undefined,
                status: r.status as RsvpStatus,
              }))
            : [],
        }));
    });
  }

  async getOccurrencesForUser(
    user: CurrentUserContext,
    rangeStart: string,
    rangeEnd: string,
    filter?: { includeWorship?: boolean; onlyMyGroups?: boolean; category?: string }
  ) {
    const includeWorship =
      filter?.includeWorship !== false &&
      !filter?.onlyMyGroups &&
      (!filter?.category || filter.category === "all" || filter.category === "Gottesdienst");

    const [activeGroupIds, events, services] = await Promise.all([
      this.getActiveGroupIds(user.userId),
      this.getCalendarEventsForUser(user),
      includeWorship ? this.getWorshipServices() : Promise.resolve([]),
    ]);
    const occurrences = [];

    for (const ev of events) {
      if (filter?.onlyMyGroups && (!ev.groupId || !activeGroupIds.has(ev.groupId))) {
        continue;
      }
      if (filter?.category && filter.category !== "all" && ev.category !== filter.category) {
        continue;
      }
      occurrences.push(...expandCalendarEvent(ev, rangeStart, rangeEnd));
    }

    for (const ws of services) {
      const occ = occurrenceFromWorshipService(ws);
      if (occ.occurrenceDate >= rangeStart && occ.occurrenceDate <= rangeEnd) {
        occurrences.push(occ);
      }
    }

    return occurrences.sort((a, b) => a.startLocal.localeCompare(b.startLocal));
  }

  async saveCalendarEvent(
    input: SaveCalendarEventInput,
    user: CurrentUserContext
  ): Promise<CalendarEvent> {
    if (!user.isAdmin) {
      if (!input.groupId || !(await this.isGroupLeader(input.groupId, user))) {
        throw new Error("Keine Berechtigung zum Bearbeiten von Terminen.");
      }
    }
    const sb = await this.client();
    const payload = {
      title: input.title.trim(),
      description: input.description?.trim() || null,
      location: input.location?.trim() || null,
      start_local: input.startLocal,
      end_local: input.endLocal,
      all_day: input.allDay,
      category: input.category,
      group_id: input.groupId ?? null,
      is_public_to_parish: input.isPublicToParish,
      recurrence_pattern: input.recurrencePattern,
      recurrence_until: input.recurrenceUntil || null,
      created_by_user_id: user.userId,
    };

    let eventId = input.id;
    if (eventId) {
      const { error } = await sb.from("calendar_events").update(payload).eq("id", eventId);
      if (error) throw new Error(error.message);
    } else {
      const { data, error } = await sb
        .from("calendar_events")
        .insert(payload)
        .select("id")
        .single();
      if (error || !data) throw new Error(error?.message || "Fehler beim Speichern.");
      eventId = Number(data.id);
    }
    this.clearRequestCache();
    const events = await this.getCalendarEventsForUser(user);
    return events.find((e) => e.id === eventId)!;
  }

  async deleteCalendarEvent(eventId: number, user: CurrentUserContext): Promise<void> {
    const sb = await this.client();
    const { data: ev } = await sb
      .from("calendar_events")
      .select("group_id")
      .eq("id", eventId)
      .maybeSingle();
    if (!ev) return;
    if (!user.isAdmin && (!ev.group_id || !(await this.isGroupLeader(Number(ev.group_id), user)))) {
      throw new Error("Keine Berechtigung.");
    }
    await sb.from("calendar_events").delete().eq("id", eventId);
  }

  async cancelOccurrenceDate(
    eventId: number,
    dateStr: string,
    user: CurrentUserContext
  ): Promise<void> {
    const sb = await this.client();
    const { data: ev } = await sb
      .from("calendar_events")
      .select("group_id, cancelled_dates")
      .eq("id", eventId)
      .maybeSingle();
    if (!ev) return;
    if (!user.isAdmin && (!ev.group_id || !(await this.isGroupLeader(Number(ev.group_id), user)))) {
      throw new Error("Keine Berechtigung.");
    }
    const current = Array.isArray(ev.cancelled_dates) ? (ev.cancelled_dates as string[]) : [];
    if (!current.includes(dateStr)) {
      await sb
        .from("calendar_events")
        .update({ cancelled_dates: [...current, dateStr] })
        .eq("id", eventId);
    }
  }

  async setEventRsvp(
    eventId: number,
    occurrenceDate: string,
    status: RsvpStatus,
    user: CurrentUserContext
  ): Promise<void> {
    const sb = await this.client();
    const { error } = await sb.from("event_rsvps").upsert(
      {
        calendar_event_id: eventId,
        occurrence_date: occurrenceDate,
        user_id: user.userId,
        status,
      },
      { onConflict: "calendar_event_id,occurrence_date,user_id" }
    );
    if (error) throw new Error(error.message);
  }

  async getAllGroups(): Promise<ParishGroupWithMembers[]> {
    return this.cached("allGroups", async () => {
      const sb = await this.client();
      const { data } = await sb
        .from("parish_groups")
        .select("*, group_memberships(*, user:profiles(display_name, email))")
        .order("name");

      return (data ?? []).map((g) => ({
        id: Number(g.id),
        name: String(g.name),
        description: String(g.description ?? ""),
        category: g.category as ParishGroupWithMembers["category"],
        joinMode: g.join_mode as ParishGroupWithMembers["joinMode"],
        regularScheduleText: g.regular_schedule_text ?? null,
        meetingPlace: g.meeting_place ?? null,
        createdAt: String(g.created_at),
        memberships: Array.isArray(g.group_memberships)
          ? g.group_memberships.map((m: Record<string, unknown>) => ({
              id: Number(m.id),
              groupId: Number(m.group_id),
              userId: String(m.user_id),
              userDisplayName:
                (m.user as { display_name?: string } | null)?.display_name ?? "Mitglied",
              userEmail: (m.user as { email?: string } | null)?.email ?? "",
              role: m.role as GroupMemberRole,
              status: m.status as "Active" | "Pending",
              joinedAt: String(m.joined_at),
            }))
          : [],
      }));
    });
  }

  async getGroupById(groupId: number): Promise<ParishGroupWithMembers | null> {
    const all = await this.getAllGroups();
    return all.find((g) => g.id === groupId) ?? null;
  }

  async createGroup(
    input: CreateGroupInput,
    user: CurrentUserContext
  ): Promise<ParishGroupWithMembers> {
    if (!user.isAdmin) throw new Error("Nur Admins dürfen neue Gruppen anlegen.");
    const sb = await this.client();
    const { data: grp, error } = await sb
      .from("parish_groups")
      .insert({
        name: input.name.trim(),
        description: input.description.trim(),
        category: input.category,
        join_mode: input.joinMode,
        regular_schedule_text: input.regularScheduleText?.trim() || null,
        meeting_place: input.meetingPlace?.trim() || null,
      })
      .select("*")
      .single();
    if (error || !grp) throw new Error(error?.message || "Fehler beim Anlegen.");

    await sb.from("group_memberships").insert({
      group_id: grp.id,
      user_id: user.userId,
      role: "Leader",
      status: "Active",
    });

    await sb.from("chat_channels").insert({
      slug: `gruppe-${grp.id}`,
      name: grp.name,
      topic: `Gruppenchat für ${grp.name}`,
      group_id: grp.id,
      is_direct_message: false,
    });

    this.clearRequestCache();
    return (await this.getGroupById(Number(grp.id)))!;
  }

  async updateGroup(
    groupId: number,
    patch: Partial<CreateGroupInput>,
    user: CurrentUserContext
  ): Promise<void> {
    if (!(await this.isGroupLeader(groupId, user))) {
      throw new Error("Keine Berechtigung.");
    }
    const sb = await this.client();
    const updateData: Record<string, unknown> = {};
    if (patch.name !== undefined) updateData.name = patch.name.trim();
    if (patch.description !== undefined) updateData.description = patch.description.trim();
    if (patch.category !== undefined) updateData.category = patch.category;
    if (patch.joinMode !== undefined) updateData.join_mode = patch.joinMode;
    if (patch.regularScheduleText !== undefined)
      updateData.regular_schedule_text = patch.regularScheduleText?.trim() || null;
    if (patch.meetingPlace !== undefined)
      updateData.meeting_place = patch.meetingPlace?.trim() || null;

    const { error } = await sb.from("parish_groups").update(updateData).eq("id", groupId);
    if (error) throw new Error(error.message);
  }

  async joinOrRequestGroup(
    groupId: number,
    user: CurrentUserContext
  ): Promise<MembershipResult> {
    const sb = await this.client();
    const grp = await this.getGroupById(groupId);
    if (!grp) throw new Error("Gruppe nicht gefunden.");
    if (grp.memberships.some((m) => m.userId === user.userId)) return "already_member";
    if (grp.joinMode === "InviteOnly") {
      throw new Error("Diese Gruppe ist nur auf Einladung zugänglich.");
    }
    const status = grp.joinMode === "Open" ? "Active" : "Pending";
    const { error } = await sb.from("group_memberships").insert({
      group_id: groupId,
      user_id: user.userId,
      role: "Member",
      status,
    });
    if (error) throw new Error(error.message);
    return status === "Active" ? "joined" : "requested";
  }

  async leaveGroup(groupId: number, user: CurrentUserContext): Promise<void> {
    const sb = await this.client();
    await sb
      .from("group_memberships")
      .delete()
      .eq("group_id", groupId)
      .eq("user_id", user.userId);
  }

  async approveMembership(
    groupId: number,
    targetUserId: string,
    user: CurrentUserContext
  ): Promise<void> {
    if (!(await this.isGroupLeader(groupId, user))) throw new Error("Keine Berechtigung.");
    const sb = await this.client();
    await sb
      .from("group_memberships")
      .update({ status: "Active" })
      .eq("group_id", groupId)
      .eq("user_id", targetUserId);
  }

  async rejectOrRemoveMembership(
    groupId: number,
    targetUserId: string,
    user: CurrentUserContext
  ): Promise<void> {
    if (!(await this.isGroupLeader(groupId, user))) throw new Error("Keine Berechtigung.");
    const sb = await this.client();
    await sb
      .from("group_memberships")
      .delete()
      .eq("group_id", groupId)
      .eq("user_id", targetUserId);
  }

  async setMemberRole(
    groupId: number,
    targetUserId: string,
    role: GroupMemberRole,
    user: CurrentUserContext
  ): Promise<void> {
    if (!(await this.isGroupLeader(groupId, user))) throw new Error("Keine Berechtigung.");
    const sb = await this.client();
    await sb
      .from("group_memberships")
      .update({ role })
      .eq("group_id", groupId)
      .eq("user_id", targetUserId);
  }

  async getAccessibleWikiPages(user: CurrentUserContext): Promise<WikiPage[]> {
    return this.cached(`accessibleWikiPages:${user.userId}`, async () => {
      const sb = await this.client();
      const [activeGroupIds, { data }] = await Promise.all([
        this.getActiveGroupIds(user.userId),
        sb
          .from("wiki_pages")
          .select(
            "*, group:parish_groups(name), updated_by:profiles(display_name), wiki_buffet_items(*, claimed_by:profiles(display_name))"
          )
          .order("enable_buffet_list", { ascending: false })
          .order("title"),
      ]);

      return (data ?? [])
        .map(
          (p): WikiPage => ({
            id: Number(p.id),
            slug: String(p.slug),
            title: String(p.title),
            category: String(p.category),
            markdownContent: String(p.markdown_content ?? ""),
            groupId: p.group_id ? Number(p.group_id) : null,
            groupName: (p.group as { name?: string } | null)?.name ?? null,
            isKirchenvorstandOnly: Boolean(p.is_kirchenvorstand_only),
            enableBuffetList: Boolean(p.enable_buffet_list),
            buffetTitle: p.buffet_title ?? null,
            updatedAt: String(p.updated_at),
            updatedByUserId: p.updated_by_user_id ?? null,
            updatedByDisplayName:
              (p.updated_by as { display_name?: string } | null)?.display_name ?? null,
            buffetItems: Array.isArray(p.wiki_buffet_items)
              ? p.wiki_buffet_items
                  .map((b: Record<string, unknown>) => ({
                    id: Number(b.id),
                    wikiPageId: Number(b.wiki_page_id),
                    itemName: String(b.item_name),
                    neededCount: Number(b.needed_count ?? 1),
                    claimedByUserId: (b.claimed_by_user_id as string | null) ?? null,
                    claimedByDisplayName:
                      (b.claimed_by_display_name as string | null) ??
                      (b.claimed_by as { display_name?: string } | null)?.display_name ??
                      null,
                    dietaryOrHelperNote: (b.dietary_or_helper_note as string | null) ?? null,
                    sortOrder: Number(b.sort_order ?? 0),
                  }))
                  .sort((a: { sortOrder: number; id: number }, b: { sortOrder: number; id: number }) => a.sortOrder - b.sortOrder || a.id - b.id)
              : [],
          })
        )
        .filter((p) => canViewWikiPage(p, user, activeGroupIds));
    });
  }

  async getWikiPageBySlug(slug: string, user: CurrentUserContext): Promise<WikiPage | null> {
    const sb = await this.client();
    const pages = await this.getAccessibleWikiPages(user);
    const page = pages.find((p) => p.slug === slug);
    if (!page) return null;

    const { data: revRows } = await sb
      .from("wiki_revisions")
      .select("*, edited_by:profiles(display_name)")
      .eq("wiki_page_id", page.id)
      .order("edited_at", { ascending: false });

    page.revisions = (revRows ?? []).map((r) => ({
      id: Number(r.id),
      wikiPageId: Number(r.wiki_page_id),
      markdownContent: String(r.markdown_content),
      summary: r.summary ?? null,
      editedAt: String(r.edited_at),
      editedByUserId: r.edited_by_user_id ?? null,
      editedByDisplayName:
        (r.edited_by as { display_name?: string } | null)?.display_name ?? null,
    }));
    return page;
  }

  async saveWikiPage(input: SaveWikiPageInput, user: CurrentUserContext): Promise<WikiPage> {
    const sb = await this.client();
    const activeGroupIds = await this.getActiveGroupIds(user.userId);
    const isKvOnly = Boolean(input.isKirchenvorstandOnly);
    const effectiveGroupId = isKvOnly ? null : input.groupId ?? null;

    if (
      !canViewWikiPage(
        { groupId: effectiveGroupId, isKirchenvorstandOnly: isKvOnly },
        user,
        activeGroupIds
      )
    ) {
      throw new Error("Keine Berechtigung.");
    }

    const now = new Date().toISOString();
    let pageId = input.id;
    let slug = "";

    if (pageId) {
      const { data: existing } = await sb
        .from("wiki_pages")
        .select("slug")
        .eq("id", pageId)
        .single();
      slug = existing?.slug ?? slugify(input.title);
      const { error } = await sb
        .from("wiki_pages")
        .update({
          title: input.title.trim(),
          category: input.category.trim() || "Allgemein",
          markdown_content: input.markdownContent,
          enable_buffet_list: input.enableBuffetList,
          buffet_title: input.enableBuffetList
            ? input.buffetTitle?.trim() || "Mitbring- & Helferliste"
            : null,
          updated_at: now,
          updated_by_user_id: user.userId,
        })
        .eq("id", pageId);
      if (error) throw new Error(error.message);
    } else {
      const baseSlug = slugify(input.title);
      slug = `${baseSlug}-${Date.now().toString(36).slice(-4)}`;
      const { data, error } = await sb
        .from("wiki_pages")
        .insert({
          slug,
          title: input.title.trim(),
          category: input.category.trim() || (isKvOnly ? "Kirchenvorstand" : "Allgemein"),
          markdown_content: input.markdownContent,
          group_id: effectiveGroupId,
          is_kirchenvorstand_only: isKvOnly,
          enable_buffet_list: input.enableBuffetList,
          buffet_title: input.enableBuffetList
            ? input.buffetTitle?.trim() || "Mitbring- & Helferliste"
            : null,
          updated_at: now,
          updated_by_user_id: user.userId,
        })
        .select("id, slug")
        .single();
      if (error || !data) throw new Error(error?.message || "Fehler beim Speichern.");
      pageId = Number(data.id);
      slug = String(data.slug);
    }

    await sb.from("wiki_revisions").insert({
      wiki_page_id: pageId,
      markdown_content: input.markdownContent,
      summary: input.revisionSummary?.trim() || (input.id ? "Aktualisiert" : "Seite erstellt"),
      edited_by_user_id: user.userId,
    });

    this.clearRequestCache();
    return (await this.getWikiPageBySlug(slug, user))!;
  }

  async addBuffetItem(
    wikiPageId: number,
    itemName: string,
    dietaryOrHelperNote: string | null,
    _user: CurrentUserContext
  ): Promise<void> {
    const sb = await this.client();
    const { error } = await sb.from("wiki_buffet_items").insert({
      wiki_page_id: wikiPageId,
      item_name: itemName.trim(),
      needed_count: 1,
      dietary_or_helper_note: dietaryOrHelperNote?.trim() || null,
      sort_order: 99,
    });
    if (error) throw new Error(error.message);
  }

  async claimBuffetItem(
    itemId: number,
    dietaryOrHelperNote: string | null,
    user: CurrentUserContext
  ): Promise<void> {
    const sb = await this.client();
    const { error } = await sb
      .from("wiki_buffet_items")
      .update({
        claimed_by_user_id: user.userId,
        claimed_by_display_name: user.displayName,
        ...(dietaryOrHelperNote !== null
          ? { dietary_or_helper_note: dietaryOrHelperNote.trim() || null }
          : {}),
      })
      .eq("id", itemId);
    if (error) throw new Error(error.message);
  }

  async unclaimBuffetItem(itemId: number, _user: CurrentUserContext): Promise<void> {
    const sb = await this.client();
    await sb
      .from("wiki_buffet_items")
      .update({ claimed_by_user_id: null, claimed_by_display_name: null })
      .eq("id", itemId);
  }

  async deleteBuffetItem(itemId: number, _user: CurrentUserContext): Promise<void> {
    const sb = await this.client();
    await sb.from("wiki_buffet_items").delete().eq("id", itemId);
  }

  async getChatChannelsForUser(user: CurrentUserContext): Promise<ChatChannelSummary[]> {
    return this.cached(`chatChannels:${user.userId}`, async () => {
      const sb = await this.client();
      const { data: rpcRows, error: rpcError } = await sb.rpc("get_chat_channel_summaries");
      if (!rpcError && Array.isArray(rpcRows)) {
        return rpcRows.map((row: Record<string, unknown>): ChatChannelSummary => {
          const isDirectMessage = Boolean(row.is_direct_message);
          const channel: ChatChannel = {
            id: Number(row.id),
            slug: String(row.slug),
            name: String(row.name),
            topic: (row.topic as string | null) ?? null,
            groupId: row.group_id != null ? Number(row.group_id) : null,
            isDirectMessage,
            participantOneId: (row.participant_one_id as string | null) ?? null,
            participantTwoId: (row.participant_two_id as string | null) ?? null,
            createdAt: String(row.created_at),
          };
          const displayTitle = isDirectMessage
            ? (row.partner_display_name as string | null) || "Direktnachricht"
            : channel.name;
          return {
            channel,
            displayTitle,
            unreadCount: Number(row.unread_count ?? 0),
            lastMessage:
              row.last_message_id != null
                ? {
                    id: Number(row.last_message_id),
                    channelId: channel.id,
                    senderUserId: String(row.last_message_sender_user_id),
                    senderDisplayName: String(
                      row.last_message_sender_display_name ?? "Mitglied"
                    ),
                    content: String(row.last_message_content ?? ""),
                    sentAt: String(row.last_message_sent_at),
                  }
                : null,
          };
        });
      }

      const [activeGroupIds, { data: channels }, { data: receipts }, { data: profiles }] =
        await Promise.all([
          this.getActiveGroupIds(user.userId),
          sb.from("chat_channels").select("*").order("name"),
          sb
            .from("chat_read_receipts")
            .select("channel_id, last_read_at")
            .eq("user_id", user.userId),
          sb.from("profiles").select("id, display_name"),
        ]);

      const visible = (channels ?? [])
        .map(
          (c): ChatChannel => ({
            id: Number(c.id),
            slug: String(c.slug),
            name: String(c.name),
            topic: c.topic ?? null,
            groupId: c.group_id ? Number(c.group_id) : null,
            isDirectMessage: Boolean(c.is_direct_message),
            participantOneId: c.participant_one_id ?? null,
            participantTwoId: c.participant_two_id ?? null,
            createdAt: String(c.created_at),
          })
        )
        .filter((c) => canAccessChatChannel(c, user, activeGroupIds));

      const receiptMap = new Map(
        (receipts ?? []).map((r) => [Number(r.channel_id), String(r.last_read_at)])
      );
      const nameMap = new Map((profiles ?? []).map((p) => [String(p.id), String(p.display_name)]));

      return Promise.all(
        visible.map(async (ch): Promise<ChatChannelSummary> => {
          const lastRead = receiptMap.get(ch.id) ?? "1970-01-01T00:00:00Z";
          const [{ count }, { data: lastMsgRows }] = await Promise.all([
            sb
              .from("chat_messages")
              .select("id", { count: "exact", head: true })
              .eq("channel_id", ch.id)
              .gt("sent_at", lastRead)
              .neq("sender_user_id", user.userId),
            sb
              .from("chat_messages")
              .select("*, sender:profiles(display_name)")
              .eq("channel_id", ch.id)
              .order("sent_at", { ascending: false })
              .limit(1),
          ]);

          const lm = lastMsgRows?.[0];
          let displayTitle = ch.name;
          if (ch.isDirectMessage) {
            const partnerId =
              ch.participantOneId === user.userId ? ch.participantTwoId : ch.participantOneId;
            displayTitle = (partnerId && nameMap.get(partnerId)) || "Direktnachricht";
          }

          return {
            channel: ch,
            displayTitle,
            unreadCount: count ?? 0,
            lastMessage: lm
              ? {
                  id: Number(lm.id),
                  channelId: Number(lm.channel_id),
                  senderUserId: String(lm.sender_user_id),
                  senderDisplayName:
                    (lm.sender as { display_name?: string } | null)?.display_name ?? "Mitglied",
                  content: String(lm.content),
                  sentAt: String(lm.sent_at),
                }
              : null,
          };
        })
      );
    });
  }

  async getTotalUnreadChatCount(user: CurrentUserContext): Promise<number> {
    return this.cached(`totalUnreadChatCount:${user.userId}`, async () => {
      const sb = await this.client();
      const { data, error } = await sb.rpc("get_total_unread_chat_count");
      if (!error && typeof data === "number") {
        return data;
      }
      const channels = await this.getChatChannelsForUser(user);
      return channels.reduce((sum, c) => sum + c.unreadCount, 0);
    });
  }

  async getChatMessages(channelId: number, _user: CurrentUserContext): Promise<ChatMessage[]> {
    const sb = await this.client();
    const { data } = await sb
      .from("chat_messages")
      .select("*, sender:profiles(display_name)")
      .eq("channel_id", channelId)
      .order("sent_at", { ascending: true })
      .limit(150);

    const map = new Map<number, { sender: string; content: string }>();
    for (const r of data ?? []) {
      map.set(Number(r.id), {
        sender: (r.sender as { display_name?: string } | null)?.display_name ?? "Mitglied",
        content: String(r.content),
      });
    }

    return (data ?? []).map((r) => {
      const reply = r.reply_to_message_id ? map.get(Number(r.reply_to_message_id)) : null;
      return {
        id: Number(r.id),
        channelId: Number(r.channel_id),
        senderUserId: String(r.sender_user_id),
        senderDisplayName:
          (r.sender as { display_name?: string } | null)?.display_name ?? "Mitglied",
        content: String(r.content),
        replyToMessageId: r.reply_to_message_id ? Number(r.reply_to_message_id) : null,
        replyToSenderName: reply?.sender ?? null,
        replyToSnippet: reply?.content.slice(0, 90) ?? null,
        sentAt: String(r.sent_at),
      };
    });
  }

  async sendChatMessage(
    channelId: number,
    content: string,
    replyToMessageId: number | null,
    user: CurrentUserContext
  ): Promise<ChatMessage> {
    const sb = await this.client();
    const { data, error } = await sb
      .from("chat_messages")
      .insert({
        channel_id: channelId,
        sender_user_id: user.userId,
        content: content.trim(),
        reply_to_message_id: replyToMessageId,
      })
      .select("*")
      .single();
    if (error || !data) throw new Error(error?.message || "Senden fehlgeschlagen.");
    await this.markChannelRead(channelId, user);
    return {
      id: Number(data.id),
      channelId,
      senderUserId: user.userId,
      senderDisplayName: user.displayName,
      content: String(data.content),
      replyToMessageId,
      sentAt: String(data.sent_at),
    };
  }

  async markChannelRead(channelId: number, user: CurrentUserContext): Promise<void> {
    const sb = await this.client();
    await sb.from("chat_read_receipts").upsert(
      {
        channel_id: channelId,
        user_id: user.userId,
        last_read_at: new Date().toISOString(),
      },
      { onConflict: "channel_id,user_id" }
    );
  }

  async getOrCreateDirectMessageChannel(
    partnerUserId: string,
    user: CurrentUserContext
  ): Promise<number> {
    const sb = await this.client();
    const [p1, p2] = [user.userId, partnerUserId].sort();
    const { data: existing } = await sb
      .from("chat_channels")
      .select("id")
      .eq("is_direct_message", true)
      .eq("participant_one_id", p1)
      .eq("participant_two_id", p2)
      .maybeSingle();

    if (existing) return Number(existing.id);

    const { data, error } = await sb
      .from("chat_channels")
      .insert({
        slug: `dm-${p1}-${p2}`,
        name: "Direktnachricht",
        topic: "Persönlicher Austausch",
        is_direct_message: true,
        participant_one_id: p1,
        participant_two_id: p2,
      })
      .select("id")
      .single();
    if (error || !data) throw new Error(error?.message || "DM konnte nicht erstellt werden.");
    return Number(data.id);
  }

  async getTicketsForUser(user: CurrentUserContext): Promise<SupportTicket[]> {
    return this.cached(`tickets:${user.userId}`, async () => {
      const sb = await this.client();
      const [activeGroupIds, { data }] = await Promise.all([
        this.getActiveGroupIds(user.userId),
        sb
          .from("support_tickets")
          .select(
            `*, created_by:profiles!support_tickets_created_by_user_id_fkey(display_name),
             assigned_to:profiles!support_tickets_assigned_to_user_id_fkey(display_name),
             assigned_group:parish_groups(name),
             comments:ticket_comments(*, author:profiles(display_name)),
             checklist:ticket_checklist_items(*, completed_by:profiles(display_name))`
          )
          .order("updated_at", { ascending: false }),
      ]);

      return (data ?? [])
        .map(
          (t): SupportTicket => ({
            id: Number(t.id),
            type: t.type as SupportTicket["type"],
            priority: t.priority as TicketPriority,
            status: t.status as TicketStatus,
            title: String(t.title),
            description: String(t.description ?? ""),
            adminNotes: t.admin_notes ?? null,
            affectedArea: t.affected_area ?? null,
            createdByUserId: String(t.created_by_user_id),
            createdByDisplayName:
              (t.created_by as { display_name?: string } | null)?.display_name ?? "Mitglied",
            assignedToUserId: t.assigned_to_user_id ?? null,
            assignedToDisplayName:
              (t.assigned_to as { display_name?: string } | null)?.display_name ?? null,
            assignedToGroupId: t.assigned_to_group_id ? Number(t.assigned_to_group_id) : null,
            assignedToGroupName:
              (t.assigned_group as { name?: string } | null)?.name ?? null,
            dueDate: t.due_date ?? null,
            isPrivate: Boolean(t.is_private),
            photoPath: t.photo_path ?? null,
            createdAt: String(t.created_at),
            updatedAt: String(t.updated_at),
            closedAt: t.closed_at ?? null,
            comments: Array.isArray(t.comments)
              ? t.comments.map((c: Record<string, unknown>) => ({
                  id: Number(c.id),
                  ticketId: Number(c.ticket_id),
                  parentCommentId: c.parent_comment_id ? Number(c.parent_comment_id) : null,
                  authorUserId: String(c.author_user_id),
                  authorDisplayName:
                    (c.author as { display_name?: string } | null)?.display_name ?? "Mitglied",
                  content: String(c.content),
                  isAdminAuthor: Boolean(c.is_admin_author),
                  createdAt: String(c.created_at),
                }))
              : [],
            checklistItems: Array.isArray(t.checklist)
              ? t.checklist.map((i: Record<string, unknown>) => ({
                  id: Number(i.id),
                  ticketId: Number(i.ticket_id),
                  title: String(i.title),
                  isDone: Boolean(i.is_done),
                  sortOrder: Number(i.sort_order ?? 0),
                  completedByUserId: (i.completed_by_user_id as string | null) ?? null,
                  completedByDisplayName:
                    (i.completed_by as { display_name?: string } | null)?.display_name ?? null,
                  completedAt: (i.completed_at as string | null) ?? null,
                }))
              : [],
          })
        )
        .filter((t) => canViewTicket(t, user, activeGroupIds));
    });
  }

  async getTicketById(ticketId: number, user: CurrentUserContext): Promise<SupportTicket | null> {
    const all = await this.getTicketsForUser(user);
    return all.find((t) => t.id === ticketId) ?? null;
  }

  async createTicket(
    input: CreateTicketInput,
    user: CurrentUserContext
  ): Promise<SupportTicket> {
    const sb = await this.client();
    let assignedUserId = input.assignedToUserId ?? null;
    let assignedGroupId = input.assignedToGroupId ?? null;
    if (input.type === "Maintenance" && !assignedUserId && !assignedGroupId) {
      const settings = await this.getTicketSettings();
      assignedUserId = settings.defaultMaintenanceUserId ?? null;
      assignedGroupId = settings.defaultMaintenanceGroupId ?? null;
    }

    const { data, error } = await sb
      .from("support_tickets")
      .insert({
        type: input.type,
        priority: input.priority,
        status: "Open",
        title: input.title.trim(),
        description: input.description.trim(),
        affected_area: input.affectedArea?.trim() || null,
        created_by_user_id: user.userId,
        assigned_to_user_id: assignedUserId,
        assigned_to_group_id: assignedGroupId,
        due_date: input.dueDate || null,
        is_private: input.isPrivate,
        photo_path: input.photoPath || null,
      })
      .select("id")
      .single();

    if (error || !data) throw new Error(error?.message || "Fehler beim Anlegen.");
    this.clearRequestCache();
    return (await this.getTicketById(Number(data.id), user))!;
  }

  async updateTicket(
    ticketId: number,
    patch: {
      status?: TicketStatus;
      priority?: TicketPriority;
      assignedToUserId?: string | null;
      assignedToGroupId?: number | null;
      dueDate?: string | null;
      adminNotes?: string | null;
    },
    user: CurrentUserContext
  ): Promise<void> {
    const sb = await this.client();
    const updateData: Record<string, unknown> = {
      updated_at: new Date().toISOString(),
      status_updated_by_user_id: user.userId,
    };
    if (patch.status !== undefined) {
      updateData.status = patch.status;
      updateData.closed_at =
        patch.status === "Closed" || patch.status === "Rejected"
          ? new Date().toISOString()
          : null;
    }
    if (patch.priority !== undefined) updateData.priority = patch.priority;
    if (patch.assignedToUserId !== undefined)
      updateData.assigned_to_user_id = patch.assignedToUserId;
    if (patch.assignedToGroupId !== undefined)
      updateData.assigned_to_group_id = patch.assignedToGroupId;
    if (patch.dueDate !== undefined) updateData.due_date = patch.dueDate;
    if (patch.adminNotes !== undefined) updateData.admin_notes = patch.adminNotes;

    const { error } = await sb
      .from("support_tickets")
      .update(updateData)
      .eq("id", ticketId);
    if (error) throw new Error(error.message);
  }

  async addTicketComment(
    ticketId: number,
    content: string,
    parentCommentId: number | null,
    user: CurrentUserContext
  ): Promise<void> {
    const sb = await this.client();
    const { error } = await sb.from("ticket_comments").insert({
      ticket_id: ticketId,
      parent_comment_id: parentCommentId,
      author_user_id: user.userId,
      content: content.trim(),
      is_admin_author: user.isAdmin,
    });
    if (error) throw new Error(error.message);
  }

  async addTicketChecklistItem(
    ticketId: number,
    title: string,
    _user: CurrentUserContext
  ): Promise<void> {
    const sb = await this.client();
    await sb.from("ticket_checklist_items").insert({
      ticket_id: ticketId,
      title: title.trim(),
      sort_order: 99,
    });
  }

  async toggleTicketChecklistItem(itemId: number, user: CurrentUserContext): Promise<void> {
    const sb = await this.client();
    const { data: item } = await sb
      .from("ticket_checklist_items")
      .select("is_done")
      .eq("id", itemId)
      .single();
    if (!item) return;
    const nextDone = !item.is_done;
    await sb
      .from("ticket_checklist_items")
      .update({
        is_done: nextDone,
        completed_by_user_id: nextDone ? user.userId : null,
        completed_at: nextDone ? new Date().toISOString() : null,
      })
      .eq("id", itemId);
  }

  async deleteTicketChecklistItem(itemId: number, _user: CurrentUserContext): Promise<void> {
    const sb = await this.client();
    await sb.from("ticket_checklist_items").delete().eq("id", itemId);
  }

  async getTicketSettings(): Promise<TicketSettings> {
    const sb = await this.client();
    const { data } = await sb.from("ticket_settings").select("*").eq("id", 1).maybeSingle();
    return {
      defaultMaintenanceUserId: data?.default_maintenance_user_id ?? null,
      defaultMaintenanceGroupId: data?.default_maintenance_group_id
        ? Number(data.default_maintenance_group_id)
        : null,
    };
  }

  async updateTicketSettings(
    settings: TicketSettings,
    user: CurrentUserContext
  ): Promise<void> {
    if (!user.isAdmin) throw new Error("Nur Admins dürfen Standard-Zuständigkeiten ändern.");
    const sb = await this.client();
    await sb.from("ticket_settings").upsert({
      id: 1,
      default_maintenance_user_id: settings.defaultMaintenanceUserId ?? null,
      default_maintenance_group_id: settings.defaultMaintenanceGroupId ?? null,
      updated_at: new Date().toISOString(),
    });
  }

  async getCouncilMeetings(user: CurrentUserContext): Promise<CouncilMeeting[]> {
    if (!user.canAccessKirchenvorstand) {
      throw new Error("Nur für den Kirchenvorstand zugänglich.");
    }
    return this.cached(`councilMeetings:${user.userId}`, async () => {
      const sb = await this.client();
      const { data } = await sb
        .from("council_meetings")
        .select(
          `*, minute_taker:profiles!council_meetings_minute_taker_user_id_fkey(display_name),
           devotion:profiles!council_meetings_devotion_user_id_fkey(display_name),
           revisions:council_protocol_revisions(*, edited_by:profiles(display_name))`
        )
        .order("start_local", { ascending: false });

      return (data ?? []).map((m) => ({
        id: Number(m.id),
        title: String(m.title),
        startLocal: String(m.start_local).replace(" ", "T"),
        endLocal: String(m.end_local).replace(" ", "T"),
        location: String(m.location),
        agendaMarkdown: m.agenda_markdown ?? null,
        notes: m.notes ?? null,
        minuteTakerUserId: m.minute_taker_user_id ?? null,
        minuteTakerDisplayName:
          (m.minute_taker as { display_name?: string } | null)?.display_name ?? null,
        devotionUserId: m.devotion_user_id ?? null,
        devotionDisplayName:
          (m.devotion as { display_name?: string } | null)?.display_name ?? null,
        devotionTopic: m.devotion_topic ?? null,
        protocolStatus: m.protocol_status as CouncilMeeting["protocolStatus"],
        draftProtocolMarkdown: m.draft_protocol_markdown ?? null,
        draftUpdatedAt: m.draft_updated_at ?? null,
        approvedProtocolMarkdown: m.approved_protocol_markdown ?? null,
        protocolApprovedOn: m.protocol_approved_on ?? null,
        approvalNumber: m.approval_number ?? null,
        approvedInMeetingNote: m.approved_in_meeting_note ?? null,
        protocolApprovedAt: m.protocol_approved_at ?? null,
        revisions: Array.isArray(m.revisions)
          ? m.revisions.map((r: Record<string, unknown>) => ({
              id: Number(r.id),
              councilMeetingId: Number(r.council_meeting_id),
              markdownContent: String(r.markdown_content),
              summary: (r.summary as string | null) ?? null,
              isApprovalSnapshot: Boolean(r.is_approval_snapshot),
              editedAt: String(r.edited_at),
              editedByUserId: (r.edited_by_user_id as string | null) ?? null,
              editedByDisplayName:
                (r.edited_by as { display_name?: string } | null)?.display_name ?? null,
            }))
          : [],
      }));
    });
  }

  async getCouncilMeetingById(
    id: number,
    user: CurrentUserContext
  ): Promise<CouncilMeeting | null> {
    const all = await this.getCouncilMeetings(user);
    return all.find((m) => m.id === id) ?? null;
  }

  async saveCouncilMeeting(
    input: SaveCouncilMeetingInput,
    user: CurrentUserContext
  ): Promise<CouncilMeeting> {
    if (!user.canAccessKirchenvorstand) throw new Error("Keine Berechtigung.");
    const sb = await this.client();
    const payload = {
      title: input.title.trim(),
      start_local: input.startLocal,
      end_local: input.endLocal,
      location: input.location.trim(),
      agenda_markdown: input.agendaMarkdown?.trim() || null,
      notes: input.notes?.trim() || null,
      minute_taker_user_id: input.minuteTakerUserId || null,
      devotion_user_id: input.devotionUserId || null,
      devotion_topic: input.devotionTopic?.trim() || null,
      created_by_user_id: user.userId,
    };

    let meetingId = input.id;
    if (meetingId) {
      await sb.from("council_meetings").update(payload).eq("id", meetingId);
    } else {
      const { data, error } = await sb
        .from("council_meetings")
        .insert(payload)
        .select("id")
        .single();
      if (error || !data) throw new Error(error?.message || "Fehler beim Speichern.");
      meetingId = Number(data.id);
    }
    this.clearRequestCache();
    return (await this.getCouncilMeetingById(meetingId, user))!;
  }

  async deleteCouncilMeeting(id: number, user: CurrentUserContext): Promise<void> {
    if (!user.canAccessKirchenvorstand) throw new Error("Keine Berechtigung.");
    const sb = await this.client();
    await sb.from("council_meetings").delete().eq("id", id);
  }

  async claimCouncilTask(
    meetingId: number,
    taskType: CouncilTaskType,
    user: CurrentUserContext
  ): Promise<void> {
    if (!user.canAccessKirchenvorstand) throw new Error("Keine Berechtigung.");
    const sb = await this.client();
    const col =
      taskType === "Protokollant" ? "minute_taker_user_id" : "devotion_user_id";
    await sb.from("council_meetings").update({ [col]: user.userId }).eq("id", meetingId);
  }

  async releaseCouncilTask(
    meetingId: number,
    taskType: CouncilTaskType,
    user: CurrentUserContext
  ): Promise<void> {
    if (!user.canAccessKirchenvorstand) throw new Error("Keine Berechtigung.");
    const sb = await this.client();
    const col =
      taskType === "Protokollant" ? "minute_taker_user_id" : "devotion_user_id";
    await sb.from("council_meetings").update({ [col]: null }).eq("id", meetingId);
  }

  async saveCouncilDraftProtocol(
    meetingId: number,
    markdown: string,
    summary: string | null,
    user: CurrentUserContext
  ): Promise<void> {
    if (!user.canAccessKirchenvorstand) throw new Error("Keine Berechtigung.");
    const sb = await this.client();
    await sb
      .from("council_meetings")
      .update({
        draft_protocol_markdown: markdown,
        draft_updated_at: new Date().toISOString(),
        draft_updated_by_user_id: user.userId,
        protocol_status: "Draft",
      })
      .eq("id", meetingId);

    await sb.from("council_protocol_revisions").insert({
      council_meeting_id: meetingId,
      markdown_content: markdown,
      summary: summary?.trim() || "Entwurf gespeichert",
      is_approval_snapshot: false,
      edited_by_user_id: user.userId,
    });
  }

  async approveCouncilProtocol(
    meetingId: number,
    input: {
      approvalNumber: string;
      approvedOn: string;
      approvedInMeetingNote?: string | null;
      finalMarkdown?: string | null;
    },
    user: CurrentUserContext
  ): Promise<void> {
    if (!user.canAccessKirchenvorstand) throw new Error("Keine Berechtigung.");
    const sb = await this.client();
    const existing = await this.getCouncilMeetingById(meetingId, user);
    const finalMd = (input.finalMarkdown ?? existing?.draftProtocolMarkdown ?? "").trim();
    if (!finalMd) throw new Error("Bitte zuerst einen Protokolltext erfassen.");

    await sb
      .from("council_meetings")
      .update({
        protocol_status: "Approved",
        approved_protocol_markdown: finalMd,
        draft_protocol_markdown: finalMd,
        approval_number: input.approvalNumber.trim(),
        protocol_approved_on: input.approvedOn,
        approved_in_meeting_note: input.approvedInMeetingNote?.trim() || null,
        protocol_approved_by_user_id: user.userId,
        protocol_approved_at: new Date().toISOString(),
      })
      .eq("id", meetingId);

    await sb.from("council_protocol_revisions").insert({
      council_meeting_id: meetingId,
      markdown_content: finalMd,
      summary: `Protokoll abgenommen (${input.approvalNumber.trim()})`,
      is_approval_snapshot: true,
      edited_by_user_id: user.userId,
    });
  }

  async getInvitations(_user: CurrentUserContext): Promise<UserInvitation[]> {
    const sb = await this.client();
    const { data } = await sb
      .from("user_invitations")
      .select("*, group:parish_groups(name), invited_by:profiles(display_name)")
      .order("created_at", { ascending: false });

    return (data ?? []).map((i) => ({
      id: Number(i.id),
      email: String(i.email),
      token: String(i.token),
      assignedRole: i.assigned_role as AppRole,
      targetGroupId: i.target_group_id ? Number(i.target_group_id) : null,
      targetGroupName: (i.group as { name?: string } | null)?.name ?? null,
      invitedByDisplayName:
        (i.invited_by as { display_name?: string } | null)?.display_name ?? null,
      createdAt: String(i.created_at),
      expiresAt: String(i.expires_at),
      acceptedAt: i.accepted_at ?? null,
    }));
  }

  async getInvitationByToken(token: string): Promise<UserInvitation | null> {
    const sb = createSupabaseAdminClient() ?? (await this.client());
    const { data } = await sb
      .from("user_invitations")
      .select("*, group:parish_groups(name)")
      .eq("token", token)
      .maybeSingle();
    if (!data) return null;
    return {
      id: Number(data.id),
      email: String(data.email),
      token: String(data.token),
      assignedRole: data.assigned_role as AppRole,
      targetGroupId: data.target_group_id ? Number(data.target_group_id) : null,
      targetGroupName: (data.group as { name?: string } | null)?.name ?? null,
      createdAt: String(data.created_at),
      expiresAt: String(data.expires_at),
      acceptedAt: data.accepted_at ?? null,
    };
  }

  async createInvitation(
    input: { email: string; assignedRole: AppRole; targetGroupId?: number | null },
    user: CurrentUserContext
  ): Promise<UserInvitation> {
    const sb = await this.client();
    const token = crypto.randomUUID().replace(/-/g, "");
    const { data, error } = await sb
      .from("user_invitations")
      .insert({
        email: input.email.trim().toLowerCase(),
        token,
        assigned_role: user.isAdmin ? input.assignedRole : "Benutzer",
        target_group_id: input.targetGroupId ?? null,
        invited_by_user_id: user.userId,
      })
      .select("*")
      .single();
    if (error || !data) throw new Error(error?.message || "Fehler beim Einladen.");
    return {
      id: Number(data.id),
      email: String(data.email),
      token: String(data.token),
      assignedRole: data.assigned_role as AppRole,
      targetGroupId: data.target_group_id ? Number(data.target_group_id) : null,
      createdAt: String(data.created_at),
      expiresAt: String(data.expires_at),
      acceptedAt: null,
    };
  }

  async revokeInvitation(id: number, _user: CurrentUserContext): Promise<void> {
    const sb = await this.client();
    await sb.from("user_invitations").delete().eq("id", id);
  }

  async getOutboxEmails(user: CurrentUserContext): Promise<OutboxEmail[]> {
    if (!user.isAdmin) throw new Error("Nur für Admins.");
    const sb = await this.client();
    const { data } = await sb
      .from("outbox_emails")
      .select("*")
      .order("created_at", { ascending: false })
      .limit(100);
    return (data ?? []).map((e) => ({
      id: Number(e.id),
      toEmail: String(e.to_email),
      subject: String(e.subject),
      htmlBody: String(e.html_body),
      actionUrl: e.action_url ?? null,
      actionLabel: e.action_label ?? null,
      createdAt: String(e.created_at),
      deliveredViaSmtp: Boolean(e.delivered_via_smtp),
    }));
  }

  async getOnboardingState(userId: string): Promise<UserOnboardingState> {
    const sb = await this.client();
    const { data } = await sb
      .from("user_onboarding_states")
      .select("*")
      .eq("user_id", userId)
      .maybeSingle();
    if (!data) {
      return {
        userId,
        status: "NotStarted",
        currentTopicKey: null,
        currentStepIndex: 0,
        completedTopicKeys: [],
        hideResumeBanner: false,
        updatedAt: new Date().toISOString(),
      };
    }
    return {
      userId: String(data.user_id),
      status: data.status as UserOnboardingState["status"],
      currentTopicKey: data.current_topic_key ?? null,
      currentStepIndex: Number(data.current_step_index ?? 0),
      completedTopicKeys: Array.isArray(data.completed_topic_keys)
        ? data.completed_topic_keys
        : [],
      hideResumeBanner: Boolean(data.hide_resume_banner),
      updatedAt: String(data.updated_at),
    };
  }

  async saveOnboardingState(state: UserOnboardingState): Promise<void> {
    const sb = await this.client();
    await sb.from("user_onboarding_states").upsert({
      user_id: state.userId,
      status: state.status,
      current_topic_key: state.currentTopicKey ?? null,
      current_step_index: state.currentStepIndex,
      completed_topic_keys: state.completedTopicKeys,
      hide_resume_banner: state.hideResumeBanner,
      updated_at: new Date().toISOString(),
    });
  }

  async exportAllDataForAdmin(user: CurrentUserContext): Promise<Record<string, unknown>> {
    if (!user.isAdmin) throw new Error("Nur für Admins.");
    const [groups, worshipServices, calendarEvents, wikiPages, tickets, councilMeetings] =
      await Promise.all([
        this.getAllGroups(),
        this.getWorshipServices(),
        this.getCalendarEventsForUser(user),
        this.getAccessibleWikiPages(user),
        this.getTicketsForUser(user),
        this.getCouncilMeetings(user),
      ]);
    return {
      exportedAt: new Date().toISOString(),
      mode: "supabase",
      groups,
      worshipServices,
      calendarEvents,
      wikiPages,
      tickets,
      councilMeetings,
    };
  }
}
