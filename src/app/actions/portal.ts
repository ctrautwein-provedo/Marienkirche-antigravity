"use server";

import { revalidatePath } from "next/cache";
import { cookies, headers } from "next/headers";
import { redirect } from "next/navigation";
import { DEMO_SESSION_COOKIE, signDemoUserId } from "@/lib/auth/demo-session";
import { validateRegistrationDetails } from "@/lib/auth/permissions";
import { getParishStore } from "@/lib/data";
import {
  acceptDemoInvitation,
  getDemoState,
  registerDemoUser,
} from "@/lib/data/demo-store";
import {
  CreateGroupInput,
  CreateTicketInput,
  SaveCalendarEventInput,
  SaveCouncilMeetingInput,
  SaveWikiPageInput,
  SaveWorshipServiceInput,
} from "@/lib/data/types";
import { isSupabaseConfigured } from "@/lib/supabase/config";
import { createSupabaseAdminClient, createSupabaseServerClient } from "@/lib/supabase/server";
import {
  AppRole,
  CouncilTaskType,
  GroupMemberRole,
  RsvpStatus,
  TicketPriority,
  TicketSettings,
  TicketStatus,
  UserOnboardingState,
} from "@/lib/types";

export type ActionResult<T = void> =
  | { ok: true; data?: T }
  | { ok: false; error: string };

async function requireUser() {
  const store = getParishStore();
  const user = await store.getCurrentUser();
  if (!user) {
    throw new Error("Bitte melden Sie sich erneut an.");
  }
  return { store, user };
}

function errMsg(e: unknown): string {
  return e instanceof Error ? e.message : "Ein unerwarteter Fehler ist aufgetreten.";
}

// -----------------------------------------------------------------------------
// Authentication Actions
// -----------------------------------------------------------------------------
export async function loginAction(input: {
  email: string;
  password: string;
}): Promise<ActionResult> {
  const email = input.email.trim().toLowerCase();
  const password = input.password;

  if (!email || !password) {
    return { ok: false, error: "Bitte E-Mail-Adresse und Passwort eingeben." };
  }

  if (!isSupabaseConfigured()) {
    const state = getDemoState();
    const profile = state.profiles.find((p) => p.email.toLowerCase() === email);
    if (!profile || password !== "Gemeinde2026!") {
      return { ok: false, error: "Ungültige Anmeldedaten. (Demo-Passwort: Gemeinde2026!)" };
    }
    if (!profile.isActive) {
      return { ok: false, error: "Dieses Konto ist deaktiviert." };
    }
    if (profile.approvalStatus === "Pending") {
      return { ok: false, error: "Ihr Zugang wartet noch auf Freischaltung durch das Pfarramt." };
    }
    if (profile.approvalStatus === "Rejected") {
      return { ok: false, error: "Ihre Registrierungsanfrage wurde leider abgelehnt." };
    }

    const cookieStore = await cookies();
    cookieStore.set(DEMO_SESSION_COOKIE, signDemoUserId(profile.id), {
      httpOnly: true,
      sameSite: "lax",
      path: "/",
      maxAge: 60 * 60 * 24 * 14,
    });
    return { ok: true };
  }

  const sb = await createSupabaseServerClient();
  const { data, error } = await sb.auth.signInWithPassword({ email, password });
  if (error || !data.user) {
    return { ok: false, error: "Anmeldung fehlgeschlagen. Bitte prüfen Sie E-Mail und Passwort." };
  }

  const { data: profile } = await sb
    .from("profiles")
    .select("is_active, approval_status")
    .eq("id", data.user.id)
    .maybeSingle();

  if (!profile?.is_active) {
    await sb.auth.signOut();
    return { ok: false, error: "Dieses Benutzerkonto wurde deaktiviert." };
  }
  if (profile.approval_status === "Pending") {
    await sb.auth.signOut();
    return { ok: false, error: "Ihr Konto wartet noch auf Freischaltung durch das Pfarramt." };
  }
  if (profile.approval_status === "Rejected") {
    await sb.auth.signOut();
    return { ok: false, error: "Ihre Registrierungsanfrage wurde abgelehnt." };
  }

  return { ok: true };
}

export async function switchDemoAccountAction(userId: string): Promise<ActionResult> {
  if (isSupabaseConfigured()) {
    return { ok: false, error: "Demo-Wechsel nur im lokalen Demo-Modus verfügbar." };
  }
  const state = getDemoState();
  const profile = state.profiles.find(
    (p) => p.id === userId && p.isActive && p.approvalStatus === "Approved"
  );
  if (!profile) {
    return { ok: false, error: "Demo-Konto nicht verfügbar." };
  }
  const cookieStore = await cookies();
  cookieStore.set(DEMO_SESSION_COOKIE, signDemoUserId(profile.id), {
    httpOnly: true,
    sameSite: "lax",
    path: "/",
    maxAge: 60 * 60 * 24 * 14,
  });
  revalidatePath("/", "layout");
  return { ok: true };
}

export async function logoutAction(): Promise<void> {
  if (!isSupabaseConfigured()) {
    const cookieStore = await cookies();
    cookieStore.delete(DEMO_SESSION_COOKIE);
  } else {
    const sb = await createSupabaseServerClient();
    await sb.auth.signOut();
  }
  redirect("/login");
}

async function getRequestOrigin(): Promise<string | null> {
  const configuredSiteUrl = process.env.NEXT_PUBLIC_SITE_URL?.trim().replace(/\/+$/, "");
  if (configuredSiteUrl) return configuredSiteUrl;

  const h = await headers();
  const origin = h.get("origin");
  if (origin && !origin.includes("localhost")) return origin.replace(/\/+$/, "");

  const host = h.get("x-forwarded-host") ?? h.get("host");
  if (host && !host.includes("localhost")) {
    const proto = h.get("x-forwarded-proto") ?? "https";
    return `${proto}://${host}`;
  }

  if (process.env.VERCEL_ENV === "production" && process.env.VERCEL_PROJECT_PRODUCTION_URL) {
    return `https://${process.env.VERCEL_PROJECT_PRODUCTION_URL}`;
  }
  if (origin) return origin.replace(/\/+$/, "");
  if (host) {
    const proto = h.get("x-forwarded-proto") ?? "http";
    return `${proto}://${host}`;
  }
  return null;
}

export async function registerAction(input: {
  email: string;
  displayName: string;
  password: string;
  selectedInterests: string[];
  note?: string;
}): Promise<ActionResult> {
  const check = validateRegistrationDetails(input.selectedInterests, input.note);
  if (!check.isValid) {
    return { ok: false, error: check.errorMessage ?? "Ungültige Angaben." };
  }
  if (input.password.length < 8) {
    return { ok: false, error: "Das Passwort muss mindestens 8 Zeichen lang sein." };
  }

  if (!isSupabaseConfigured()) {
    const res = registerDemoUser({
      email: input.email,
      displayName: input.displayName,
      selectedInterests: check.normalizedInterests,
      note: check.normalizedNote,
    });
    return res.ok ? { ok: true } : { ok: false, error: res.error };
  }

  const origin = await getRequestOrigin();
  const sb = await createSupabaseServerClient();
  const { error } = await sb.auth.signUp({
    email: input.email.trim().toLowerCase(),
    password: input.password,
    options: {
      emailRedirectTo: origin ? `${origin}/api/auth/callback` : undefined,
      data: {
        display_name: input.displayName.trim(),
        registration_interests: check.normalizedInterests,
        registration_note: check.normalizedNote,
      },
    },
  });
  if (error) {
    return { ok: false, error: error.message };
  }
  return { ok: true };
}

export async function acceptInvitationAction(input: {
  token: string;
  displayName: string;
  password: string;
}): Promise<ActionResult> {
  if (input.password.length < 8) {
    return { ok: false, error: "Das Passwort muss mindestens 8 Zeichen lang sein." };
  }

  if (!isSupabaseConfigured()) {
    const res = acceptDemoInvitation({
      token: input.token,
      displayName: input.displayName,
    });
    if (!res.ok) return { ok: false, error: res.error };
    const cookieStore = await cookies();
    cookieStore.set(DEMO_SESSION_COOKIE, signDemoUserId(res.userId), {
      httpOnly: true,
      sameSite: "lax",
      path: "/",
      maxAge: 60 * 60 * 24 * 14,
    });
    return { ok: true };
  }

  const store = getParishStore();
  const inv = await store.getInvitationByToken(input.token);
  if (!inv || inv.acceptedAt || new Date(inv.expiresAt) < new Date()) {
    return { ok: false, error: "Einladung ungültig oder abgelaufen." };
  }

  const adminClient = createSupabaseAdminClient();
  if (!adminClient) {
    return {
      ok: false,
      error:
        "Server-Konfiguration unvollständig (SUPABASE_SERVICE_ROLE_KEY fehlt). Bitte Administrator informieren.",
    };
  }

  const { data, error } = await adminClient.auth.admin.createUser({
    email: inv.email,
    password: input.password,
    email_confirm: true,
    user_metadata: {
      display_name: input.displayName.trim(),
    },
  });
  if (error || !data.user) {
    return { ok: false, error: error?.message || "Registrierung fehlgeschlagen." };
  }

  const { error: profileError } = await adminClient
    .from("profiles")
    .update({
      display_name: input.displayName.trim(),
      approval_status: "Approved",
      approved_at: new Date().toISOString(),
      roles: [inv.assignedRole],
    })
    .eq("id", data.user.id);
  if (profileError) {
    return { ok: false, error: "Profil konnte nicht freigeschaltet werden." };
  }

  if (inv.targetGroupId) {
    await adminClient.from("group_memberships").upsert(
      {
        group_id: inv.targetGroupId,
        user_id: data.user.id,
        role: "Member",
        status: "Active",
      },
      { onConflict: "group_id,user_id" }
    );
  }
  await adminClient
    .from("user_invitations")
    .update({ accepted_at: new Date().toISOString() })
    .eq("id", inv.id);

  const sb = await createSupabaseServerClient();
  await sb.auth.signInWithPassword({
    email: inv.email,
    password: input.password,
  });

  return { ok: true };
}

// -----------------------------------------------------------------------------
// Worship Actions
// -----------------------------------------------------------------------------
export async function selfSignupWorshipAction(assignmentId: number): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.selfSignupWorshipSlot(assignmentId, user);
    revalidatePath("/");
    revalidatePath("/gottesdienste");
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function releaseWorshipAction(assignmentId: number): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.releaseWorshipSlot(assignmentId, user);
    revalidatePath("/");
    revalidatePath("/gottesdienste");
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function saveWorshipServiceAction(
  input: SaveWorshipServiceInput
): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.saveWorshipService(input, user);
    revalidatePath("/");
    revalidatePath("/gottesdienste");
    revalidatePath("/kalender");
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function deleteWorshipServiceAction(serviceId: number): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.deleteWorshipService(serviceId, user);
    revalidatePath("/");
    revalidatePath("/gottesdienste");
    revalidatePath("/kalender");
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

// -----------------------------------------------------------------------------
// Calendar Actions
// -----------------------------------------------------------------------------
export async function saveCalendarEventAction(
  input: SaveCalendarEventInput
): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.saveCalendarEvent(input, user);
    revalidatePath("/");
    revalidatePath("/kalender");
    if (input.groupId) revalidatePath(`/gruppen/${input.groupId}`);
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function deleteCalendarEventAction(eventId: number): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.deleteCalendarEvent(eventId, user);
    revalidatePath("/");
    revalidatePath("/kalender");
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function cancelOccurrenceAction(
  eventId: number,
  dateStr: string
): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.cancelOccurrenceDate(eventId, dateStr, user);
    revalidatePath("/");
    revalidatePath("/kalender");
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function setEventRsvpAction(
  eventId: number,
  occurrenceDate: string,
  status: RsvpStatus
): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.setEventRsvp(eventId, occurrenceDate, status, user);
    revalidatePath("/kalender");
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

// -----------------------------------------------------------------------------
// Group Actions
// -----------------------------------------------------------------------------
export async function createGroupAction(
  input: CreateGroupInput
): Promise<ActionResult<number>> {
  try {
    const { store, user } = await requireUser();
    const grp = await store.createGroup(input, user);
    revalidatePath("/");
    revalidatePath("/gruppen");
    revalidatePath("/chat");
    return { ok: true, data: grp.id };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function updateGroupAction(
  groupId: number,
  patch: Partial<CreateGroupInput>
): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.updateGroup(groupId, patch, user);
    revalidatePath("/gruppen");
    revalidatePath(`/gruppen/${groupId}`);
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function joinGroupAction(groupId: number): Promise<ActionResult<string>> {
  try {
    const { store, user } = await requireUser();
    const res = await store.joinOrRequestGroup(groupId, user);
    revalidatePath("/");
    revalidatePath("/gruppen");
    revalidatePath(`/gruppen/${groupId}`);
    revalidatePath("/chat");
    return { ok: true, data: res };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function leaveGroupAction(groupId: number): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.leaveGroup(groupId, user);
    revalidatePath("/");
    revalidatePath("/gruppen");
    revalidatePath(`/gruppen/${groupId}`);
    revalidatePath("/chat");
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function approveMembershipAction(
  groupId: number,
  targetUserId: string
): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.approveMembership(groupId, targetUserId, user);
    revalidatePath(`/gruppen/${groupId}`);
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function removeMembershipAction(
  groupId: number,
  targetUserId: string
): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.rejectOrRemoveMembership(groupId, targetUserId, user);
    revalidatePath(`/gruppen/${groupId}`);
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function setGroupMemberRoleAction(
  groupId: number,
  targetUserId: string,
  role: GroupMemberRole
): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.setMemberRole(groupId, targetUserId, role, user);
    revalidatePath(`/gruppen/${groupId}`);
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

// -----------------------------------------------------------------------------
// Wiki & Mitbringlisten Actions
// -----------------------------------------------------------------------------
export async function saveWikiPageAction(
  input: SaveWikiPageInput
): Promise<ActionResult<string>> {
  try {
    const { store, user } = await requireUser();
    const page = await store.saveWikiPage(input, user);
    revalidatePath("/");
    revalidatePath("/wiki");
    revalidatePath(`/wiki/${page.slug}`);
    if (page.groupId) revalidatePath(`/gruppen/${page.groupId}`);
    return { ok: true, data: page.slug };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function addBuffetItemAction(
  wikiPageId: number,
  slug: string,
  itemName: string,
  note: string | null
): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.addBuffetItem(wikiPageId, itemName, note, user);
    revalidatePath("/");
    revalidatePath(`/wiki/${slug}`);
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function claimBuffetItemAction(
  itemId: number,
  slug: string,
  note: string | null
): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.claimBuffetItem(itemId, note, user);
    revalidatePath("/");
    revalidatePath(`/wiki/${slug}`);
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function unclaimBuffetItemAction(
  itemId: number,
  slug: string
): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.unclaimBuffetItem(itemId, user);
    revalidatePath("/");
    revalidatePath(`/wiki/${slug}`);
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function deleteBuffetItemAction(
  itemId: number,
  slug: string
): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.deleteBuffetItem(itemId, user);
    revalidatePath("/");
    revalidatePath(`/wiki/${slug}`);
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

// -----------------------------------------------------------------------------
// Chat Actions
// -----------------------------------------------------------------------------
export async function sendChatMessageAction(
  channelId: number,
  content: string,
  replyToMessageId: number | null
): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.sendChatMessage(channelId, content, replyToMessageId, user);
    revalidatePath("/chat");
    revalidatePath("/");
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function markChannelReadAction(channelId: number): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.markChannelRead(channelId, user);
    revalidatePath("/chat");
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function startDirectMessageAction(
  partnerUserId: string
): Promise<ActionResult<number>> {
  try {
    const { store, user } = await requireUser();
    const channelId = await store.getOrCreateDirectMessageChannel(partnerUserId, user);
    revalidatePath("/chat");
    return { ok: true, data: channelId };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

// -----------------------------------------------------------------------------
// Ticket Actions
// -----------------------------------------------------------------------------
export async function createTicketAction(
  input: CreateTicketInput
): Promise<ActionResult<number>> {
  try {
    const { store, user } = await requireUser();
    const t = await store.createTicket(input, user);
    revalidatePath("/");
    revalidatePath("/tickets");
    return { ok: true, data: t.id };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function updateTicketAction(
  ticketId: number,
  patch: {
    status?: TicketStatus;
    priority?: TicketPriority;
    assignedToUserId?: string | null;
    assignedToGroupId?: number | null;
    dueDate?: string | null;
    adminNotes?: string | null;
  }
): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.updateTicket(ticketId, patch, user);
    revalidatePath("/");
    revalidatePath("/tickets");
    revalidatePath(`/tickets/${ticketId}`);
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function addTicketCommentAction(
  ticketId: number,
  content: string,
  parentCommentId: number | null
): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.addTicketComment(ticketId, content, parentCommentId, user);
    revalidatePath(`/tickets/${ticketId}`);
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function addTicketChecklistItemAction(
  ticketId: number,
  title: string
): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.addTicketChecklistItem(ticketId, title, user);
    revalidatePath(`/tickets/${ticketId}`);
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function toggleTicketChecklistItemAction(
  ticketId: number,
  itemId: number
): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.toggleTicketChecklistItem(itemId, user);
    revalidatePath(`/tickets/${ticketId}`);
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function deleteTicketChecklistItemAction(
  ticketId: number,
  itemId: number
): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.deleteTicketChecklistItem(itemId, user);
    revalidatePath(`/tickets/${ticketId}`);
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function updateTicketSettingsAction(
  settings: TicketSettings
): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.updateTicketSettings(settings, user);
    revalidatePath("/tickets");
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

// -----------------------------------------------------------------------------
// Kirchenvorstand Actions
// -----------------------------------------------------------------------------
export async function saveCouncilMeetingAction(
  input: SaveCouncilMeetingInput
): Promise<ActionResult<number>> {
  try {
    const { store, user } = await requireUser();
    const m = await store.saveCouncilMeeting(input, user);
    revalidatePath("/");
    revalidatePath("/kirchenvorstand");
    revalidatePath(`/kirchenvorstand/${m.id}`);
    return { ok: true, data: m.id };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function deleteCouncilMeetingAction(id: number): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.deleteCouncilMeeting(id, user);
    revalidatePath("/");
    revalidatePath("/kirchenvorstand");
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function claimCouncilTaskAction(
  meetingId: number,
  taskType: CouncilTaskType
): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.claimCouncilTask(meetingId, taskType, user);
    revalidatePath("/");
    revalidatePath("/kirchenvorstand");
    revalidatePath(`/kirchenvorstand/${meetingId}`);
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function releaseCouncilTaskAction(
  meetingId: number,
  taskType: CouncilTaskType
): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.releaseCouncilTask(meetingId, taskType, user);
    revalidatePath("/");
    revalidatePath("/kirchenvorstand");
    revalidatePath(`/kirchenvorstand/${meetingId}`);
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function saveCouncilDraftAction(
  meetingId: number,
  markdown: string,
  summary: string | null
): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.saveCouncilDraftProtocol(meetingId, markdown, summary, user);
    revalidatePath("/kirchenvorstand");
    revalidatePath(`/kirchenvorstand/${meetingId}`);
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function approveCouncilProtocolAction(
  meetingId: number,
  input: {
    approvalNumber: string;
    approvedOn: string;
    approvedInMeetingNote?: string | null;
    finalMarkdown?: string | null;
  }
): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.approveCouncilProtocol(meetingId, input, user);
    revalidatePath("/kirchenvorstand");
    revalidatePath(`/kirchenvorstand/${meetingId}`);
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

// -----------------------------------------------------------------------------
// Administration, Profile & Onboarding Actions
// -----------------------------------------------------------------------------
export async function approveRegistrationAction(
  targetUserId: string
): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    if (!user.canApproveRegistrations) throw new Error("Keine Berechtigung.");
    await store.approveRegistration(targetUserId, user.userId);
    revalidatePath("/");
    revalidatePath("/verwaltung");
    revalidatePath("/mitglieder");
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function rejectRegistrationAction(
  targetUserId: string
): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    if (!user.canApproveRegistrations) throw new Error("Keine Berechtigung.");
    await store.rejectRegistration(targetUserId, user.userId);
    revalidatePath("/");
    revalidatePath("/verwaltung");
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function updateUserAdminAction(
  targetUserId: string,
  roles: AppRole[],
  isActive: boolean
): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    if (!user.isAdmin) throw new Error("Nur Admins dürfen Benutzerrollen bearbeiten.");
    await store.updateUserAdmin(targetUserId, { roles, isActive });
    revalidatePath("/verwaltung");
    revalidatePath("/mitglieder");
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function createInvitationAction(input: {
  email: string;
  assignedRole: AppRole;
  targetGroupId?: number | null;
}): Promise<ActionResult<string>> {
  try {
    const { store, user } = await requireUser();
    const inv = await store.createInvitation(input, user);
    revalidatePath("/verwaltung");
    if (input.targetGroupId) revalidatePath(`/gruppen/${input.targetGroupId}`);
    return { ok: true, data: inv.token };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function revokeInvitationAction(id: number): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.revokeInvitation(id, user);
    revalidatePath("/verwaltung");
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function updateOwnProfileAction(patch: {
  displayName: string;
  phoneNumber?: string | null;
  phoneVisibleToMembers: boolean;
  bio?: string | null;
  receiveTicketCommentEmails: boolean;
}): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.updateOwnProfile(user.userId, patch);
    revalidatePath("/", "layout");
    revalidatePath("/profil");
    revalidatePath("/mitglieder");
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}

export async function saveOnboardingAction(
  next: Omit<UserOnboardingState, "userId" | "updatedAt">
): Promise<ActionResult> {
  try {
    const { store, user } = await requireUser();
    await store.saveOnboardingState({
      ...next,
      userId: user.userId,
      updatedAt: new Date().toISOString(),
    });
    revalidatePath("/hilfe");
    return { ok: true };
  } catch (e) {
    return { ok: false, error: errMsg(e) };
  }
}
