import { cookies } from "next/headers";
import { DEMO_SESSION_COOKIE, verifyDemoSessionToken } from "@/lib/auth/demo-session";
import {
  buildUserContext,
  canAccessChatChannel,
  canViewTicket,
  canViewWikiPage,
  validateRegistrationDetails,
} from "@/lib/auth/permissions";
import {
  addDaysToDateOnly,
  expandCalendarEvent,
  occurrenceFromWorshipService,
} from "@/lib/calendar/recurrence";
import { createInitialDemoState, DemoDatabaseState } from "@/lib/data/demo-seed";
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
import {
  AppRole,
  CalendarEvent,
  CalendarOccurrence,
  ChatChannelSummary,
  ChatMessage,
  CouncilMeeting,
  CouncilTaskType,
  CurrentUserContext,
  GroupMemberRole,
  OutboxEmail,
  ParishGroupWithMembers,
  RsvpStatus,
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

declare global {
  var __gemeindeDemoState: DemoDatabaseState | undefined;
}

export function getDemoState(): DemoDatabaseState {
  if (!globalThis.__gemeindeDemoState) {
    globalThis.__gemeindeDemoState = createInitialDemoState();
  }
  return globalThis.__gemeindeDemoState;
}

function nextDemoId(state: DemoDatabaseState): number {
  state.nextId += 1;
  return state.nextId;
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

function getActiveGroupIds(state: DemoDatabaseState, userId: string): Set<number> {
  return new Set(
    state.memberships
      .filter((m) => m.userId === userId && m.status === "Active")
      .map((m) => m.groupId)
  );
}

function isGroupLeader(state: DemoDatabaseState, groupId: number, user: CurrentUserContext): boolean {
  if (user.isAdmin) return true;
  return state.memberships.some(
    (m) =>
      m.groupId === groupId &&
      m.userId === user.userId &&
      m.status === "Active" &&
      m.role === "Leader"
  );
}

function enrichGroup(state: DemoDatabaseState, gId: number): ParishGroupWithMembers | null {
  const g = state.groups.find((x) => x.id === gId);
  if (!g) return null;
  const memberships = state.memberships
    .filter((m) => m.groupId === g.id)
    .map((m) => {
      const p = state.profiles.find((u) => u.id === m.userId);
      return {
        ...m,
        userDisplayName: p?.displayName ?? "Mitglied",
        userEmail: p?.email ?? "",
      };
    })
    .sort((a, b) => (a.role === b.role ? a.joinedAt.localeCompare(b.joinedAt) : a.role === "Leader" ? -1 : 1));
  return { ...g, memberships };
}

function enrichWikiPage(state: DemoDatabaseState, page: WikiPage): WikiPage {
  const grp = page.groupId ? state.groups.find((g) => g.id === page.groupId) : null;
  return {
    ...page,
    groupName: grp?.name ?? null,
    buffetItems: state.wikiBuffetItems
      .filter((b) => b.wikiPageId === page.id)
      .sort((a, b) => a.sortOrder - b.sortOrder || a.id - b.id),
    revisions: state.wikiRevisions
      .filter((r) => r.wikiPageId === page.id)
      .sort((a, b) => b.editedAt.localeCompare(a.editedAt)),
  };
}

export function registerDemoUser(input: {
  email: string;
  displayName: string;
  selectedInterests: string[];
  note?: string | null;
}): { ok: true } | { ok: false; error: string } {
  const state = getDemoState();
  const email = input.email.trim().toLowerCase();
  if (!email || !email.includes("@")) {
    return { ok: false, error: "Bitte eine gültige E-Mail-Adresse eingeben." };
  }
  if (!input.displayName.trim()) {
    return { ok: false, error: "Bitte Ihren Namen eingeben." };
  }
  if (state.profiles.some((p) => p.email.toLowerCase() === email)) {
    return { ok: false, error: "Für diese E-Mail-Adresse existiert bereits ein Konto." };
  }

  const check = validateRegistrationDetails(input.selectedInterests, input.note);
  if (!check.isValid) {
    return { ok: false, error: check.errorMessage ?? "Ungültige Eingaben." };
  }

  const id = `u-${nextDemoId(state)}`;
  state.profiles.push({
    id,
    email,
    displayName: input.displayName.trim(),
    phoneVisibleToMembers: false,
    bio: null,
    receiveTicketCommentEmails: true,
    isActive: true,
    approvalStatus: "Pending",
    registrationInterests: check.normalizedInterests,
    registrationNote: check.normalizedNote,
    roles: ["Benutzer"],
    createdAt: new Date().toISOString(),
  });
  state.outboxEmails.unshift({
    id: nextDemoId(state),
    toEmail: email,
    subject: "Registrierung eingegangen – Marienkirche Portal",
    htmlBody: `<p>Hallo ${input.displayName.trim()}, Ihre Registrierung wartet auf Freischaltung durch das Pfarramt.</p>`,
    createdAt: new Date().toISOString(),
    deliveredViaSmtp: false,
  });
  return { ok: true };
}

export function acceptDemoInvitation(input: {
  token: string;
  displayName: string;
}): { ok: true; userId: string } | { ok: false; error: string } {
  const state = getDemoState();
  const inv = state.invitations.find((i) => i.token === input.token && !i.acceptedAt);
  if (!inv) {
    return { ok: false, error: "Einladungslink ungültig oder bereits verwendet." };
  }
  if (new Date(inv.expiresAt) < new Date()) {
    return { ok: false, error: "Dieser Einladungslink ist abgelaufen." };
  }
  if (!input.displayName.trim()) {
    return { ok: false, error: "Bitte Ihren Namen angeben." };
  }

  const existing = state.profiles.find((p) => p.email.toLowerCase() === inv.email.toLowerCase());
  const userId = existing?.id ?? `u-${nextDemoId(state)}`;
  if (!existing) {
    state.profiles.push({
      id: userId,
      email: inv.email,
      displayName: input.displayName.trim(),
      phoneVisibleToMembers: false,
      bio: null,
      receiveTicketCommentEmails: true,
      isActive: true,
      approvalStatus: "Approved",
      registrationInterests: ["gemeindemitglied"],
      roles: [inv.assignedRole],
      createdAt: new Date().toISOString(),
      approvedAt: new Date().toISOString(),
    });
  } else {
    existing.approvalStatus = "Approved";
    existing.isActive = true;
    if (!existing.roles.includes(inv.assignedRole)) {
      existing.roles.push(inv.assignedRole);
    }
  }

  if (inv.targetGroupId) {
    const already = state.memberships.find(
      (m) => m.groupId === inv.targetGroupId && m.userId === userId
    );
    if (!already) {
      state.memberships.push({
        id: nextDemoId(state),
        groupId: inv.targetGroupId,
        userId,
        role: "Member",
        status: "Active",
        joinedAt: new Date().toISOString(),
      });
    } else {
      already.status = "Active";
    }
  }

  inv.acceptedAt = new Date().toISOString();
  return { ok: true, userId };
}

export class DemoParishStore implements ParishStore {
  async getCurrentUser(): Promise<CurrentUserContext | null> {
    const cookieStore = await cookies();
    const raw = cookieStore.get(DEMO_SESSION_COOKIE)?.value;
    const userId = verifyDemoSessionToken(raw);
    if (!userId) return null;

    const state = getDemoState();
    const profile = state.profiles.find((p) => p.id === userId);
    if (!profile || !profile.isActive || profile.approvalStatus !== "Approved") {
      return null;
    }
    return buildUserContext(profile);
  }

  async getProfileById(userId: string): Promise<UserProfile | null> {
    const state = getDemoState();
    return state.profiles.find((p) => p.id === userId) ?? null;
  }

  async getApprovedProfiles(): Promise<UserProfile[]> {
    const state = getDemoState();
    return state.profiles
      .filter((p) => p.isActive && p.approvalStatus === "Approved")
      .sort((a, b) => a.displayName.localeCompare(b.displayName, "de"));
  }

  async getAllProfilesForAdmin(): Promise<UserProfile[]> {
    const state = getDemoState();
    return [...state.profiles].sort((a, b) => a.displayName.localeCompare(b.displayName, "de"));
  }

  async getRegistrationRequests(): Promise<UserProfile[]> {
    const state = getDemoState();
    return state.profiles
      .filter(
        (p) =>
          p.approvalStatus === "Pending" ||
          p.approvalStatus === "Rejected" ||
          p.registrationInterests.length > 0 ||
          Boolean(p.registrationNote)
      )
      .sort((a, b) => b.createdAt.localeCompare(a.createdAt));
  }

  async getPendingRegistrationsCount(): Promise<number> {
    const state = getDemoState();
    return state.profiles.filter((p) => p.isActive && p.approvalStatus === "Pending").length;
  }

  async approveRegistration(targetUserId: string, approverUserId: string): Promise<void> {
    const state = getDemoState();
    const user = state.profiles.find((p) => p.id === targetUserId);
    if (!user) throw new Error("Benutzerkonto nicht gefunden.");
    user.approvalStatus = "Approved";
    user.approvedAt = new Date().toISOString();
    user.approvedByUserId = approverUserId;
    state.outboxEmails.unshift({
      id: nextDemoId(state),
      toEmail: user.email,
      subject: "Ihr Zugang wurde freigeschaltet – Marienkirche Portal",
      htmlBody: `<p>Hallo ${user.displayName}, Ihr Zugang zum Gemeindeportal wurde freigeschaltet.</p>`,
      actionUrl: "/login",
      actionLabel: "Jetzt anmelden",
      createdAt: new Date().toISOString(),
      deliveredViaSmtp: false,
    });
  }

  async rejectRegistration(targetUserId: string, approverUserId: string): Promise<void> {
    const state = getDemoState();
    const user = state.profiles.find((p) => p.id === targetUserId);
    if (!user) throw new Error("Benutzerkonto nicht gefunden.");
    user.approvalStatus = "Rejected";
    user.approvedAt = new Date().toISOString();
    user.approvedByUserId = approverUserId;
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
    const state = getDemoState();
    const user = state.profiles.find((p) => p.id === userId);
    if (!user) throw new Error("Profil nicht gefunden.");
    user.displayName = patch.displayName.trim() || user.displayName;
    user.phoneNumber = patch.phoneNumber?.trim() || null;
    user.phoneVisibleToMembers = patch.phoneVisibleToMembers;
    user.bio = patch.bio?.trim() || null;
    user.receiveTicketCommentEmails = patch.receiveTicketCommentEmails;
  }

  async updateUserAdmin(
    targetUserId: string,
    patch: { roles: AppRole[]; isActive: boolean }
  ): Promise<void> {
    const state = getDemoState();
    const user = state.profiles.find((p) => p.id === targetUserId);
    if (!user) throw new Error("Benutzer nicht gefunden.");
    user.roles = patch.roles.length > 0 ? patch.roles : ["Benutzer"];
    user.isActive = patch.isActive;
  }

  async getDashboardSnapshot(user: CurrentUserContext): Promise<DashboardSnapshot> {
    const state = getDemoState();
    const today = new Date().toISOString().slice(0, 10);
    const services = [...state.worshipServices].sort((a, b) =>
      a.startLocal.localeCompare(b.startLocal)
    );
    const upcomingServices = services.filter((s) => s.startLocal.slice(0, 10) >= today);
    const effectiveServices = upcomingServices.length > 0 ? upcomingServices : services;
    const nextWorship = effectiveServices[0] ?? null;

    const openSlots = effectiveServices
      .flatMap((service) =>
        service.assignments
          .filter((a) => a.allowSelfSignup && !a.assignedUserId && !a.assignedGroupId)
          .map((assignment) => ({ service, assignment }))
      )
      .slice(0, 6);

    const upcomingOccurrences = await this.getOccurrencesForUser(
      user,
      today,
      addDaysToDateOnly(today, 30)
    );

    const activeGroupIds = getActiveGroupIds(state, user.userId);
    const myGroups = state.groups
      .filter((g) => activeGroupIds.has(g.id))
      .map((g) => enrichGroup(state, g.id)!)
      .filter(Boolean);

    const pages = await this.getAccessibleWikiPages(user);
    const buffetPages = pages.filter((p) => p.enableBuffetList);

    const meetings = user.canAccessKirchenvorstand
      ? await this.getCouncilMeetings(user)
      : [];
    const upcomingMeeting =
      meetings
        .filter((m) => m.startLocal.slice(0, 10) >= today)
        .sort((a, b) => a.startLocal.localeCompare(b.startLocal))[0] ??
      meetings[0] ??
      null;

    const allTickets = await this.getTicketsForUser(user);
    const activeTickets = allTickets.filter(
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

    const pendingRegistrationsCount = user.canApproveRegistrations
      ? await this.getPendingRegistrationsCount()
      : 0;

    const unreadChatCount = await this.getTotalUnreadChatCount(user);

    return {
      nextWorship,
      openSlots,
      upcomingOccurrences,
      myGroups,
      buffetPages,
      nextCouncilMeeting: upcomingMeeting,
      assignedTickets,
      createdTickets,
      pendingRegistrationsCount,
      unreadChatCount,
    };
  }

  async getWorshipServices(): Promise<WorshipService[]> {
    const state = getDemoState();
    return [...state.worshipServices].sort((a, b) =>
      a.startLocal.localeCompare(b.startLocal)
    );
  }

  async saveWorshipService(
    input: SaveWorshipServiceInput,
    user: CurrentUserContext
  ): Promise<WorshipService> {
    if (!user.canPlanWorship) {
      throw new Error("Keine Berechtigung zum Planen von Gottesdiensten.");
    }
    const state = getDemoState();
    const id = input.id ?? nextDemoId(state);

    const assignments = input.assignments.map((a) => {
      const assignedUser = a.assignedUserId
        ? state.profiles.find((p) => p.id === a.assignedUserId)
        : null;
      const assignedGroup = a.assignedGroupId
        ? state.groups.find((g) => g.id === a.assignedGroupId)
        : null;
      const isFilled = Boolean(assignedUser || assignedGroup);
      return {
        id: nextDemoId(state),
        worshipServiceId: id,
        roleType: a.roleType,
        customRoleTitle: a.customRoleTitle ?? null,
        assignedUserId: a.assignedUserId ?? null,
        assignedUserDisplayName: assignedUser?.displayName ?? null,
        assignedGroupId: a.assignedGroupId ?? null,
        assignedGroupName: assignedGroup?.name ?? null,
        allowSelfSignup: a.allowSelfSignup,
        status: isFilled ? ("Confirmed" as const) : ("Open" as const),
        notes: a.notes ?? null,
      };
    });

    const entity: WorshipService = {
      id,
      title: input.title.trim(),
      liturgicalDay: input.liturgicalDay?.trim() || null,
      startLocal: input.startLocal,
      endLocal: input.endLocal,
      location: input.location.trim() || "Marienkirche Leipzig-Stötteritz (Lochmannstr. 1)",
      hasCommunion: input.hasCommunion,
      hasBaptism: input.hasBaptism,
      isFamilyService: input.isFamilyService,
      hasChurchCoffee: input.hasChurchCoffee,
      specialFeatures: input.specialFeatures?.trim() || null,
      offeringPurpose: input.offeringPurpose?.trim() || null,
      internalNotes: input.internalNotes?.trim() || null,
      assignments,
    };

    const idx = state.worshipServices.findIndex((w) => w.id === id);
    if (idx >= 0) {
      state.worshipServices[idx] = entity;
    } else {
      state.worshipServices.push(entity);
    }
    return entity;
  }

  async deleteWorshipService(serviceId: number, user: CurrentUserContext): Promise<void> {
    if (!user.canPlanWorship) {
      throw new Error("Keine Berechtigung zum Löschen von Gottesdiensten.");
    }
    const state = getDemoState();
    state.worshipServices = state.worshipServices.filter((s) => s.id !== serviceId);
  }

  async selfSignupWorshipSlot(assignmentId: number, user: CurrentUserContext): Promise<void> {
    const state = getDemoState();
    for (const ws of state.worshipServices) {
      const slot = ws.assignments.find((a) => a.id === assignmentId);
      if (slot) {
        if (!slot.allowSelfSignup) {
          throw new Error("Dieser Dienst ist nicht zur Selbst-Eintragung freigegeben.");
        }
        if (slot.assignedUserId && slot.assignedUserId !== user.userId) {
          throw new Error("Dieser Dienst ist bereits vergeben.");
        }
        slot.assignedUserId = user.userId;
        slot.assignedUserDisplayName = user.displayName;
        slot.status = "Assigned";
        return;
      }
    }
    throw new Error("Dienst-Eintrag nicht gefunden.");
  }

  async releaseWorshipSlot(assignmentId: number, user: CurrentUserContext): Promise<void> {
    const state = getDemoState();
    for (const ws of state.worshipServices) {
      const slot = ws.assignments.find((a) => a.id === assignmentId);
      if (slot) {
        if (!user.canPlanWorship && slot.assignedUserId !== user.userId) {
          throw new Error("Sie können nur Ihren eigenen Dienst freigeben.");
        }
        slot.assignedUserId = null;
        slot.assignedUserDisplayName = null;
        slot.status = "Open";
        return;
      }
    }
  }

  async getCalendarEventsForUser(user: CurrentUserContext): Promise<CalendarEvent[]> {
    const state = getDemoState();
    const activeGroupIds = getActiveGroupIds(state, user.userId);
    return state.calendarEvents
      .filter(
        (ev) =>
          user.isAdmin ||
          ev.isPublicToParish ||
          (ev.groupId != null && activeGroupIds.has(ev.groupId))
      )
      .map((ev) => ({
        ...ev,
        rsvps: state.eventRsvps.filter((r) => r.calendarEventId === ev.id),
      }));
  }

  async getOccurrencesForUser(
    user: CurrentUserContext,
    rangeStart: string,
    rangeEnd: string,
    filter?: { includeWorship?: boolean; onlyMyGroups?: boolean; category?: string }
  ): Promise<CalendarOccurrence[]> {
    const state = getDemoState();
    const activeGroupIds = getActiveGroupIds(state, user.userId);
    const events = await this.getCalendarEventsForUser(user);

    const occurrences: CalendarOccurrence[] = [];
    for (const ev of events) {
      if (filter?.onlyMyGroups && (!ev.groupId || !activeGroupIds.has(ev.groupId))) {
        continue;
      }
      if (filter?.category && filter.category !== "all" && ev.category !== filter.category) {
        continue;
      }
      occurrences.push(...expandCalendarEvent(ev, rangeStart, rangeEnd));
    }

    const includeWorship = filter?.includeWorship !== false;
    if (
      includeWorship &&
      !filter?.onlyMyGroups &&
      (!filter?.category || filter.category === "all" || filter.category === "Gottesdienst")
    ) {
      for (const ws of state.worshipServices) {
        const occ = occurrenceFromWorshipService(ws);
        if (occ.occurrenceDate >= rangeStart && occ.occurrenceDate <= rangeEnd) {
          occurrences.push(occ);
        }
      }
    }

    return occurrences.sort((a, b) => a.startLocal.localeCompare(b.startLocal));
  }

  async saveCalendarEvent(
    input: SaveCalendarEventInput,
    user: CurrentUserContext
  ): Promise<CalendarEvent> {
    const state = getDemoState();
    if (!user.isAdmin) {
      if (!input.groupId || !isGroupLeader(state, input.groupId, user)) {
        throw new Error("Nur Admins oder Gruppenleiter dürfen Termine anlegen oder bearbeiten.");
      }
    }
    const id = input.id ?? nextDemoId(state);
    const grp = input.groupId ? state.groups.find((g) => g.id === input.groupId) : null;
    const existing = state.calendarEvents.find((e) => e.id === id);

    const entity: CalendarEvent = {
      id,
      title: input.title.trim(),
      description: input.description?.trim() || null,
      location: input.location?.trim() || null,
      startLocal: input.startLocal,
      endLocal: input.endLocal,
      allDay: input.allDay,
      category: input.category,
      groupId: input.groupId ?? null,
      groupName: grp?.name ?? null,
      isPublicToParish: input.isPublicToParish,
      recurrencePattern: input.recurrencePattern,
      recurrenceUntil: input.recurrenceUntil || null,
      cancelledDates: existing?.cancelledDates ?? [],
      createdByUserId: existing?.createdByUserId ?? user.userId,
    };

    const idx = state.calendarEvents.findIndex((e) => e.id === id);
    if (idx >= 0) state.calendarEvents[idx] = entity;
    else state.calendarEvents.push(entity);
    return entity;
  }

  async deleteCalendarEvent(eventId: number, user: CurrentUserContext): Promise<void> {
    const state = getDemoState();
    const ev = state.calendarEvents.find((e) => e.id === eventId);
    if (!ev) return;
    if (!user.isAdmin && (!ev.groupId || !isGroupLeader(state, ev.groupId, user))) {
      throw new Error("Keine Berechtigung zum Löschen dieses Termins.");
    }
    state.calendarEvents = state.calendarEvents.filter((e) => e.id !== eventId);
  }

  async cancelOccurrenceDate(
    eventId: number,
    dateStr: string,
    user: CurrentUserContext
  ): Promise<void> {
    const state = getDemoState();
    const ev = state.calendarEvents.find((e) => e.id === eventId);
    if (!ev) return;
    if (!user.isAdmin && (!ev.groupId || !isGroupLeader(state, ev.groupId, user))) {
      throw new Error("Keine Berechtigung zum Absagen dieses Einzeltermins.");
    }
    if (!ev.cancelledDates.includes(dateStr)) {
      ev.cancelledDates.push(dateStr);
    }
  }

  async setEventRsvp(
    eventId: number,
    occurrenceDate: string,
    status: RsvpStatus,
    user: CurrentUserContext
  ): Promise<void> {
    const state = getDemoState();
    const existing = state.eventRsvps.find(
      (r) =>
        r.calendarEventId === eventId &&
        r.occurrenceDate === occurrenceDate &&
        r.userId === user.userId
    );
    if (existing) {
      existing.status = status;
    } else {
      state.eventRsvps.push({
        id: nextDemoId(state),
        calendarEventId: eventId,
        occurrenceDate,
        userId: user.userId,
        userDisplayName: user.displayName,
        status,
      });
    }
  }

  async getAllGroups(): Promise<ParishGroupWithMembers[]> {
    const state = getDemoState();
    return state.groups
      .map((g) => enrichGroup(state, g.id)!)
      .sort((a, b) => a.name.localeCompare(b.name, "de"));
  }

  async getGroupById(groupId: number): Promise<ParishGroupWithMembers | null> {
    const state = getDemoState();
    return enrichGroup(state, groupId);
  }

  async createGroup(
    input: CreateGroupInput,
    user: CurrentUserContext
  ): Promise<ParishGroupWithMembers> {
    if (!user.isAdmin) {
      throw new Error("Nur Admins können neue Gruppen anlegen.");
    }
    const state = getDemoState();
    const id = nextDemoId(state);
    const group = {
      id,
      name: input.name.trim(),
      description: input.description.trim(),
      category: input.category,
      joinMode: input.joinMode,
      regularScheduleText: input.regularScheduleText?.trim() || null,
      meetingPlace: input.meetingPlace?.trim() || null,
      createdAt: new Date().toISOString(),
    };
    state.groups.push(group);
    state.memberships.push({
      id: nextDemoId(state),
      groupId: id,
      userId: user.userId,
      role: "Leader",
      status: "Active",
      joinedAt: new Date().toISOString(),
    });
    state.chatChannels.push({
      id: nextDemoId(state),
      slug: `gruppe-${id}`,
      name: group.name,
      topic: `Gruppenchat für ${group.name}`,
      groupId: id,
      isDirectMessage: false,
      createdAt: new Date().toISOString(),
    });
    return enrichGroup(state, id)!;
  }

  async updateGroup(
    groupId: number,
    patch: Partial<CreateGroupInput>,
    user: CurrentUserContext
  ): Promise<void> {
    const state = getDemoState();
    if (!isGroupLeader(state, groupId, user)) {
      throw new Error("Nur Gruppenleiter oder Admins können die Gruppe bearbeiten.");
    }
    const g = state.groups.find((x) => x.id === groupId);
    if (!g) throw new Error("Gruppe nicht gefunden.");
    if (patch.name !== undefined) g.name = patch.name.trim();
    if (patch.description !== undefined) g.description = patch.description.trim();
    if (patch.category !== undefined) g.category = patch.category;
    if (patch.joinMode !== undefined) g.joinMode = patch.joinMode;
    if (patch.regularScheduleText !== undefined)
      g.regularScheduleText = patch.regularScheduleText?.trim() || null;
    if (patch.meetingPlace !== undefined)
      g.meetingPlace = patch.meetingPlace?.trim() || null;
  }

  async joinOrRequestGroup(
    groupId: number,
    user: CurrentUserContext
  ): Promise<MembershipResult> {
    const state = getDemoState();
    const group = state.groups.find((g) => g.id === groupId);
    if (!group) throw new Error("Gruppe nicht gefunden.");

    const existing = state.memberships.find(
      (m) => m.groupId === groupId && m.userId === user.userId
    );
    if (existing) return "already_member";

    if (group.joinMode === "InviteOnly") {
      throw new Error("Diese Gruppe ist nur per Einladung zugänglich.");
    }

    const status = group.joinMode === "Open" ? "Active" : "Pending";
    state.memberships.push({
      id: nextDemoId(state),
      groupId,
      userId: user.userId,
      role: "Member",
      status,
      joinedAt: new Date().toISOString(),
    });
    return status === "Active" ? "joined" : "requested";
  }

  async leaveGroup(groupId: number, user: CurrentUserContext): Promise<void> {
    const state = getDemoState();
    state.memberships = state.memberships.filter(
      (m) => !(m.groupId === groupId && m.userId === user.userId)
    );
  }

  async approveMembership(
    groupId: number,
    targetUserId: string,
    user: CurrentUserContext
  ): Promise<void> {
    const state = getDemoState();
    if (!isGroupLeader(state, groupId, user)) {
      throw new Error("Nur Gruppenleiter oder Admins können Anfragen bestätigen.");
    }
    const m = state.memberships.find(
      (x) => x.groupId === groupId && x.userId === targetUserId
    );
    if (m) m.status = "Active";
  }

  async rejectOrRemoveMembership(
    groupId: number,
    targetUserId: string,
    user: CurrentUserContext
  ): Promise<void> {
    const state = getDemoState();
    if (!isGroupLeader(state, groupId, user)) {
      throw new Error("Keine Berechtigung.");
    }
    state.memberships = state.memberships.filter(
      (m) => !(m.groupId === groupId && m.userId === targetUserId)
    );
  }

  async setMemberRole(
    groupId: number,
    targetUserId: string,
    role: GroupMemberRole,
    user: CurrentUserContext
  ): Promise<void> {
    const state = getDemoState();
    if (!isGroupLeader(state, groupId, user)) {
      throw new Error("Keine Berechtigung.");
    }
    const m = state.memberships.find(
      (x) => x.groupId === groupId && x.userId === targetUserId
    );
    if (m) m.role = role;
  }

  async getAccessibleWikiPages(user: CurrentUserContext): Promise<WikiPage[]> {
    const state = getDemoState();
    const activeGroupIds = getActiveGroupIds(state, user.userId);
    return state.wikiPages
      .filter((p) => canViewWikiPage(p, user, activeGroupIds))
      .map((p) => enrichWikiPage(state, p))
      .sort((a, b) => Number(b.enableBuffetList) - Number(a.enableBuffetList) || a.title.localeCompare(b.title, "de"));
  }

  async getWikiPageBySlug(slug: string, user: CurrentUserContext): Promise<WikiPage | null> {
    const state = getDemoState();
    const page = state.wikiPages.find((p) => p.slug === slug);
    if (!page) return null;
    const activeGroupIds = getActiveGroupIds(state, user.userId);
    if (!canViewWikiPage(page, user, activeGroupIds)) {
      throw new Error("Kein Zugriff auf diese Wiki-Seite.");
    }
    return enrichWikiPage(state, page);
  }

  async saveWikiPage(input: SaveWikiPageInput, user: CurrentUserContext): Promise<WikiPage> {
    const state = getDemoState();
    const activeGroupIds = getActiveGroupIds(state, user.userId);
    const isKvOnly = Boolean(input.isKirchenvorstandOnly);
    const effectiveGroupId = isKvOnly ? null : input.groupId ?? null;

    if (
      !canViewWikiPage(
        { groupId: effectiveGroupId, isKirchenvorstandOnly: isKvOnly },
        user,
        activeGroupIds
      )
    ) {
      throw new Error("Keine Berechtigung für diesen Wiki-Bereich.");
    }

    const now = new Date().toISOString();
    if (input.id) {
      const existing = state.wikiPages.find((p) => p.id === input.id);
      if (!existing) throw new Error("Wiki-Seite nicht gefunden.");
      if (!canViewWikiPage(existing, user, activeGroupIds)) {
        throw new Error("Keine Berechtigung zum Bearbeiten dieser Seite.");
      }
      existing.title = input.title.trim();
      existing.category = input.category.trim() || "Allgemein";
      existing.markdownContent = input.markdownContent;
      existing.enableBuffetList = input.enableBuffetList;
      existing.buffetTitle = input.enableBuffetList
        ? input.buffetTitle?.trim() || "Mitbring- & Helferliste"
        : null;
      existing.updatedAt = now;
      existing.updatedByUserId = user.userId;
      existing.updatedByDisplayName = user.displayName;
      state.wikiRevisions.push({
        id: nextDemoId(state),
        wikiPageId: existing.id,
        markdownContent: input.markdownContent,
        summary: input.revisionSummary?.trim() || "Seite aktualisiert",
        editedAt: now,
        editedByUserId: user.userId,
        editedByDisplayName: user.displayName,
      });
      return enrichWikiPage(state, existing);
    }

    const baseSlug = slugify(input.title);
    let slug = baseSlug;
    let n = 2;
    while (state.wikiPages.some((p) => p.slug === slug)) {
      slug = `${baseSlug}-${n++}`;
    }

    const id = nextDemoId(state);
    const created: WikiPage = {
      id,
      slug,
      title: input.title.trim(),
      category: input.category.trim() || (isKvOnly ? "Kirchenvorstand" : "Allgemein"),
      markdownContent: input.markdownContent,
      groupId: effectiveGroupId,
      isKirchenvorstandOnly: isKvOnly,
      enableBuffetList: input.enableBuffetList,
      buffetTitle: input.enableBuffetList
        ? input.buffetTitle?.trim() || "Mitbring- & Helferliste"
        : null,
      updatedAt: now,
      updatedByUserId: user.userId,
      updatedByDisplayName: user.displayName,
      buffetItems: [],
      revisions: [],
    };
    state.wikiPages.push(created);
    state.wikiRevisions.push({
      id: nextDemoId(state),
      wikiPageId: id,
      markdownContent: input.markdownContent,
      summary: "Seite erstellt",
      editedAt: now,
      editedByUserId: user.userId,
      editedByDisplayName: user.displayName,
    });
    return enrichWikiPage(state, created);
  }

  async addBuffetItem(
    wikiPageId: number,
    itemName: string,
    dietaryOrHelperNote: string | null,
    user: CurrentUserContext
  ): Promise<void> {
    const state = getDemoState();
    const page = state.wikiPages.find((p) => p.id === wikiPageId);
    if (!page) throw new Error("Wiki-Seite nicht gefunden.");
    const activeGroupIds = getActiveGroupIds(state, user.userId);
    if (!canViewWikiPage(page, user, activeGroupIds)) {
      throw new Error("Kein Zugriff.");
    }
    const maxSort = state.wikiBuffetItems
      .filter((b) => b.wikiPageId === wikiPageId)
      .reduce((acc, b) => Math.max(acc, b.sortOrder), 0);

    state.wikiBuffetItems.push({
      id: nextDemoId(state),
      wikiPageId,
      itemName: itemName.trim(),
      neededCount: 1,
      dietaryOrHelperNote: dietaryOrHelperNote?.trim() || null,
      sortOrder: maxSort + 1,
    });
  }

  async claimBuffetItem(
    itemId: number,
    dietaryOrHelperNote: string | null,
    user: CurrentUserContext
  ): Promise<void> {
    const state = getDemoState();
    const item = state.wikiBuffetItems.find((b) => b.id === itemId);
    if (!item) throw new Error("Eintrag nicht gefunden.");
    if (item.claimedByUserId && item.claimedByUserId !== user.userId) {
      throw new Error("Dieser Beitrag wurde bereits übernommen.");
    }
    item.claimedByUserId = user.userId;
    item.claimedByDisplayName = user.displayName;
    if (dietaryOrHelperNote !== null) {
      item.dietaryOrHelperNote = dietaryOrHelperNote.trim() || null;
    }
  }

  async unclaimBuffetItem(itemId: number, user: CurrentUserContext): Promise<void> {
    const state = getDemoState();
    const item = state.wikiBuffetItems.find((b) => b.id === itemId);
    if (!item) return;
    if (!user.isAdmin && item.claimedByUserId !== user.userId) {
      throw new Error("Nur eigene Einträge können freigegeben werden.");
    }
    item.claimedByUserId = null;
    item.claimedByDisplayName = null;
  }

  async deleteBuffetItem(itemId: number, user: CurrentUserContext): Promise<void> {
    const state = getDemoState();
    const item = state.wikiBuffetItems.find((b) => b.id === itemId);
    if (!item) return;
    const page = state.wikiPages.find((p) => p.id === item.wikiPageId);
    if (page && !canViewWikiPage(page, user, getActiveGroupIds(state, user.userId))) {
      throw new Error("Kein Zugriff.");
    }
    state.wikiBuffetItems = state.wikiBuffetItems.filter((b) => b.id !== itemId);
  }

  async getChatChannelsForUser(user: CurrentUserContext): Promise<ChatChannelSummary[]> {
    const state = getDemoState();
    const activeGroupIds = getActiveGroupIds(state, user.userId);
    const receipts = state.chatReadReceipts[user.userId] ?? {};

    const visible = state.chatChannels.filter((c) =>
      canAccessChatChannel(c, user, activeGroupIds)
    );

    return visible
      .map((ch) => {
        const lastRead = receipts[ch.id] ?? "";
        const msgs = state.chatMessages
          .filter((m) => m.channelId === ch.id)
          .sort((a, b) => a.sentAt.localeCompare(b.sentAt));
        const unreadCount = msgs.filter(
          (m) => m.senderUserId !== user.userId && m.sentAt > lastRead
        ).length;
        const lastMessage = msgs.length > 0 ? msgs[msgs.length - 1] : null;

        let displayTitle = ch.name;
        if (ch.isDirectMessage) {
          const partnerId =
            ch.participantOneId === user.userId ? ch.participantTwoId : ch.participantOneId;
          const partner = state.profiles.find((p) => p.id === partnerId);
          displayTitle = partner?.displayName ?? "Direktnachricht";
        }
        return { channel: ch, displayTitle, unreadCount, lastMessage };
      })
      .sort((a, b) => {
        if (a.channel.isDirectMessage !== b.channel.isDirectMessage) {
          return a.channel.isDirectMessage ? 1 : -1;
        }
        if (Boolean(a.channel.groupId) !== Boolean(b.channel.groupId)) {
          return a.channel.groupId ? 1 : -1;
        }
        return a.displayTitle.localeCompare(b.displayTitle, "de");
      });
  }

  async getTotalUnreadChatCount(user: CurrentUserContext): Promise<number> {
    const channels = await this.getChatChannelsForUser(user);
    return channels.reduce((sum, c) => sum + c.unreadCount, 0);
  }

  async getChatMessages(channelId: number, user: CurrentUserContext): Promise<ChatMessage[]> {
    const state = getDemoState();
    const ch = state.chatChannels.find((c) => c.id === channelId);
    if (!ch) throw new Error("Kanal nicht gefunden.");
    if (!canAccessChatChannel(ch, user, getActiveGroupIds(state, user.userId))) {
      throw new Error("Kein Zugriff auf diesen Chat-Kanal.");
    }
    return state.chatMessages
      .filter((m) => m.channelId === channelId)
      .sort((a, b) => a.sentAt.localeCompare(b.sentAt));
  }

  async sendChatMessage(
    channelId: number,
    content: string,
    replyToMessageId: number | null,
    user: CurrentUserContext
  ): Promise<ChatMessage> {
    const state = getDemoState();
    const ch = state.chatChannels.find((c) => c.id === channelId);
    if (!ch) throw new Error("Kanal nicht gefunden.");
    if (!canAccessChatChannel(ch, user, getActiveGroupIds(state, user.userId))) {
      throw new Error("Kein Zugriff auf diesen Chat-Kanal.");
    }
    const trimmed = content.trim();
    if (!trimmed) throw new Error("Nachricht darf nicht leer sein.");

    const replyTarget = replyToMessageId
      ? state.chatMessages.find((m) => m.id === replyToMessageId && m.channelId === channelId)
      : null;

    const now = new Date().toISOString();
    const msg: ChatMessage = {
      id: nextDemoId(state),
      channelId,
      senderUserId: user.userId,
      senderDisplayName: user.displayName,
      content: trimmed,
      replyToMessageId: replyTarget?.id ?? null,
      replyToSenderName: replyTarget?.senderDisplayName ?? null,
      replyToSnippet: replyTarget?.content.slice(0, 90) ?? null,
      sentAt: now,
    };
    state.chatMessages.push(msg);
    await this.markChannelRead(channelId, user);
    return msg;
  }

  async markChannelRead(channelId: number, user: CurrentUserContext): Promise<void> {
    const state = getDemoState();
    if (!state.chatReadReceipts[user.userId]) {
      state.chatReadReceipts[user.userId] = {};
    }
    state.chatReadReceipts[user.userId][channelId] = new Date().toISOString();
  }

  async getOrCreateDirectMessageChannel(
    partnerUserId: string,
    user: CurrentUserContext
  ): Promise<number> {
    const state = getDemoState();
    if (partnerUserId === user.userId) {
      throw new Error("Direktnachricht an sich selbst ist nicht möglich.");
    }
    const [p1, p2] = [user.userId, partnerUserId].sort();
    const existing = state.chatChannels.find(
      (c) =>
        c.isDirectMessage &&
        c.participantOneId === p1 &&
        c.participantTwoId === p2
    );
    if (existing) return existing.id;

    const partner = state.profiles.find((p) => p.id === partnerUserId);
    const id = nextDemoId(state);
    state.chatChannels.push({
      id,
      slug: `dm-${p1}-${p2}`,
      name: partner?.displayName ?? "Direktnachricht",
      topic: "Persönlicher Austausch",
      isDirectMessage: true,
      participantOneId: p1,
      participantTwoId: p2,
      createdAt: new Date().toISOString(),
    });
    return id;
  }

  async getTicketsForUser(user: CurrentUserContext): Promise<SupportTicket[]> {
    const state = getDemoState();
    const activeGroupIds = getActiveGroupIds(state, user.userId);
    return state.tickets
      .filter((t) => canViewTicket(t, user, activeGroupIds))
      .sort((a, b) => b.updatedAt.localeCompare(a.updatedAt));
  }

  async getTicketById(ticketId: number, user: CurrentUserContext): Promise<SupportTicket | null> {
    const state = getDemoState();
    const ticket = state.tickets.find((t) => t.id === ticketId);
    if (!ticket) return null;
    if (!canViewTicket(ticket, user, getActiveGroupIds(state, user.userId))) {
      throw new Error("Dieses Ticket ist vertraulich.");
    }
    return ticket;
  }

  async createTicket(
    input: CreateTicketInput,
    user: CurrentUserContext
  ): Promise<SupportTicket> {
    const state = getDemoState();
    let assignedUserId = input.assignedToUserId ?? null;
    let assignedGroupId = input.assignedToGroupId ?? null;
    if (input.type === "Maintenance" && !assignedUserId && !assignedGroupId) {
      assignedUserId = state.ticketSettings.defaultMaintenanceUserId ?? null;
      assignedGroupId = state.ticketSettings.defaultMaintenanceGroupId ?? null;
    }

    const assignedUser = assignedUserId
      ? state.profiles.find((p) => p.id === assignedUserId)
      : null;
    const assignedGroup = assignedGroupId
      ? state.groups.find((g) => g.id === assignedGroupId)
      : null;

    const now = new Date().toISOString();
    const ticket: SupportTicket = {
      id: nextDemoId(state),
      type: input.type,
      priority: input.priority,
      status: "Open",
      title: input.title.trim(),
      description: input.description.trim(),
      affectedArea: input.affectedArea?.trim() || null,
      createdByUserId: user.userId,
      createdByDisplayName: user.displayName,
      assignedToUserId: assignedUserId,
      assignedToDisplayName: assignedUser?.displayName ?? null,
      assignedToGroupId: assignedGroupId,
      assignedToGroupName: assignedGroup?.name ?? null,
      dueDate: input.dueDate || null,
      isPrivate: input.isPrivate,
      photoPath: input.photoPath || null,
      createdAt: now,
      updatedAt: now,
      comments: [],
      checklistItems: [],
    };
    state.tickets.unshift(ticket);
    return ticket;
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
    const state = getDemoState();
    const ticket = state.tickets.find((t) => t.id === ticketId);
    if (!ticket) throw new Error("Ticket nicht gefunden.");
    if (!canViewTicket(ticket, user, getActiveGroupIds(state, user.userId))) {
      throw new Error("Keine Berechtigung.");
    }
    const now = new Date().toISOString();
    if (patch.status !== undefined) {
      ticket.status = patch.status;
      ticket.closedAt =
        patch.status === "Closed" || patch.status === "Rejected" ? now : null;
    }
    if (patch.priority !== undefined) ticket.priority = patch.priority;
    if (patch.assignedToUserId !== undefined) {
      ticket.assignedToUserId = patch.assignedToUserId;
      ticket.assignedToDisplayName = patch.assignedToUserId
        ? state.profiles.find((p) => p.id === patch.assignedToUserId)?.displayName ?? null
        : null;
    }
    if (patch.assignedToGroupId !== undefined) {
      ticket.assignedToGroupId = patch.assignedToGroupId;
      ticket.assignedToGroupName = patch.assignedToGroupId
        ? state.groups.find((g) => g.id === patch.assignedToGroupId)?.name ?? null
        : null;
    }
    if (patch.dueDate !== undefined) ticket.dueDate = patch.dueDate;
    if (patch.adminNotes !== undefined) ticket.adminNotes = patch.adminNotes;
    ticket.updatedAt = now;
  }

  async addTicketComment(
    ticketId: number,
    content: string,
    parentCommentId: number | null,
    user: CurrentUserContext
  ): Promise<void> {
    const state = getDemoState();
    const ticket = state.tickets.find((t) => t.id === ticketId);
    if (!ticket) throw new Error("Ticket nicht gefunden.");
    if (!canViewTicket(ticket, user, getActiveGroupIds(state, user.userId))) {
      throw new Error("Keine Berechtigung.");
    }
    const now = new Date().toISOString();
    ticket.comments.push({
      id: nextDemoId(state),
      ticketId,
      parentCommentId,
      authorUserId: user.userId,
      authorDisplayName: user.displayName,
      content: content.trim(),
      isAdminAuthor: user.isAdmin,
      createdAt: now,
    });
    ticket.updatedAt = now;
  }

  async addTicketChecklistItem(
    ticketId: number,
    title: string,
    user: CurrentUserContext
  ): Promise<void> {
    const state = getDemoState();
    const ticket = state.tickets.find((t) => t.id === ticketId);
    if (!ticket) throw new Error("Ticket nicht gefunden.");
    if (!canViewTicket(ticket, user, getActiveGroupIds(state, user.userId))) {
      throw new Error("Keine Berechtigung.");
    }
    ticket.checklistItems.push({
      id: nextDemoId(state),
      ticketId,
      title: title.trim(),
      isDone: false,
      sortOrder: ticket.checklistItems.length + 1,
    });
  }

  async toggleTicketChecklistItem(itemId: number, user: CurrentUserContext): Promise<void> {
    const state = getDemoState();
    for (const ticket of state.tickets) {
      const item = ticket.checklistItems.find((i) => i.id === itemId);
      if (item) {
        if (!canViewTicket(ticket, user, getActiveGroupIds(state, user.userId))) {
          throw new Error("Keine Berechtigung.");
        }
        item.isDone = !item.isDone;
        item.completedByUserId = item.isDone ? user.userId : null;
        item.completedByDisplayName = item.isDone ? user.displayName : null;
        item.completedAt = item.isDone ? new Date().toISOString() : null;
        return;
      }
    }
  }

  async deleteTicketChecklistItem(itemId: number, user: CurrentUserContext): Promise<void> {
    const state = getDemoState();
    for (const ticket of state.tickets) {
      const idx = ticket.checklistItems.findIndex((i) => i.id === itemId);
      if (idx >= 0) {
        if (!canViewTicket(ticket, user, getActiveGroupIds(state, user.userId))) {
          throw new Error("Keine Berechtigung.");
        }
        ticket.checklistItems.splice(idx, 1);
        return;
      }
    }
  }

  async getTicketSettings(): Promise<TicketSettings> {
    return getDemoState().ticketSettings;
  }

  async updateTicketSettings(
    settings: TicketSettings,
    user: CurrentUserContext
  ): Promise<void> {
    if (!user.isAdmin) throw new Error("Nur Admins dürfen Standard-Zuständigkeiten ändern.");
    getDemoState().ticketSettings = settings;
  }

  async getCouncilMeetings(user: CurrentUserContext): Promise<CouncilMeeting[]> {
    if (!user.canAccessKirchenvorstand) {
      throw new Error("Nur für den Kirchenvorstand zugänglich.");
    }
    return [...getDemoState().councilMeetings].sort((a, b) =>
      b.startLocal.localeCompare(a.startLocal)
    );
  }

  async getCouncilMeetingById(
    id: number,
    user: CurrentUserContext
  ): Promise<CouncilMeeting | null> {
    if (!user.canAccessKirchenvorstand) {
      throw new Error("Nur für den Kirchenvorstand zugänglich.");
    }
    return getDemoState().councilMeetings.find((m) => m.id === id) ?? null;
  }

  async saveCouncilMeeting(
    input: SaveCouncilMeetingInput,
    user: CurrentUserContext
  ): Promise<CouncilMeeting> {
    if (!user.canAccessKirchenvorstand) {
      throw new Error("Keine Berechtigung.");
    }
    const state = getDemoState();
    const id = input.id ?? nextDemoId(state);
    const existing = state.councilMeetings.find((m) => m.id === id);

    const minuteTaker = input.minuteTakerUserId
      ? state.profiles.find((p) => p.id === input.minuteTakerUserId)
      : null;
    const devotion = input.devotionUserId
      ? state.profiles.find((p) => p.id === input.devotionUserId)
      : null;

    const meeting: CouncilMeeting = {
      id,
      title: input.title.trim(),
      startLocal: input.startLocal,
      endLocal: input.endLocal,
      location: input.location.trim() || "Pfarrhaus, Dorstigstraße 5",
      agendaMarkdown: input.agendaMarkdown?.trim() || null,
      notes: input.notes?.trim() || null,
      minuteTakerUserId: input.minuteTakerUserId || null,
      minuteTakerDisplayName: minuteTaker?.displayName ?? null,
      devotionUserId: input.devotionUserId || null,
      devotionDisplayName: devotion?.displayName ?? null,
      devotionTopic: input.devotionTopic?.trim() || null,
      protocolStatus: existing?.protocolStatus ?? "None",
      draftProtocolMarkdown: existing?.draftProtocolMarkdown ?? null,
      draftUpdatedAt: existing?.draftUpdatedAt ?? null,
      approvedProtocolMarkdown: existing?.approvedProtocolMarkdown ?? null,
      protocolApprovedOn: existing?.protocolApprovedOn ?? null,
      approvalNumber: existing?.approvalNumber ?? null,
      approvedInMeetingNote: existing?.approvedInMeetingNote ?? null,
      protocolApprovedAt: existing?.protocolApprovedAt ?? null,
      revisions: existing?.revisions ?? [],
    };
    const idx = state.councilMeetings.findIndex((m) => m.id === id);
    if (idx >= 0) state.councilMeetings[idx] = meeting;
    else state.councilMeetings.unshift(meeting);
    return meeting;
  }

  async deleteCouncilMeeting(id: number, user: CurrentUserContext): Promise<void> {
    if (!user.canAccessKirchenvorstand) throw new Error("Keine Berechtigung.");
    const state = getDemoState();
    state.councilMeetings = state.councilMeetings.filter((m) => m.id !== id);
  }

  async claimCouncilTask(
    meetingId: number,
    taskType: CouncilTaskType,
    user: CurrentUserContext
  ): Promise<void> {
    if (!user.canAccessKirchenvorstand) throw new Error("Keine Berechtigung.");
    const m = getDemoState().councilMeetings.find((x) => x.id === meetingId);
    if (!m) throw new Error("Sitzung nicht gefunden.");
    if (taskType === "Protokollant") {
      if (m.minuteTakerUserId && m.minuteTakerUserId !== user.userId) {
        throw new Error("Bereits von einem anderen KV-Mitglied übernommen.");
      }
      m.minuteTakerUserId = user.userId;
      m.minuteTakerDisplayName = user.displayName;
    } else {
      if (m.devotionUserId && m.devotionUserId !== user.userId) {
        throw new Error("Bereits von einem anderen KV-Mitglied übernommen.");
      }
      m.devotionUserId = user.userId;
      m.devotionDisplayName = user.displayName;
    }
  }

  async releaseCouncilTask(
    meetingId: number,
    taskType: CouncilTaskType,
    user: CurrentUserContext
  ): Promise<void> {
    if (!user.canAccessKirchenvorstand) throw new Error("Keine Berechtigung.");
    const m = getDemoState().councilMeetings.find((x) => x.id === meetingId);
    if (!m) return;
    if (taskType === "Protokollant" && (user.isAdmin || m.minuteTakerUserId === user.userId)) {
      m.minuteTakerUserId = null;
      m.minuteTakerDisplayName = null;
    } else if (taskType === "Andacht" && (user.isAdmin || m.devotionUserId === user.userId)) {
      m.devotionUserId = null;
      m.devotionDisplayName = null;
    }
  }

  async saveCouncilDraftProtocol(
    meetingId: number,
    markdown: string,
    summary: string | null,
    user: CurrentUserContext
  ): Promise<void> {
    if (!user.canAccessKirchenvorstand) throw new Error("Keine Berechtigung.");
    const state = getDemoState();
    const m = state.councilMeetings.find((x) => x.id === meetingId);
    if (!m) throw new Error("Sitzung nicht gefunden.");
    const now = new Date().toISOString();
    m.draftProtocolMarkdown = markdown;
    m.draftUpdatedAt = now;
    if (m.protocolStatus === "None") m.protocolStatus = "Draft";
    m.revisions = m.revisions ?? [];
    m.revisions.unshift({
      id: nextDemoId(state),
      councilMeetingId: m.id,
      markdownContent: markdown,
      summary: summary?.trim() || "Entwurf gespeichert",
      isApprovalSnapshot: false,
      editedAt: now,
      editedByUserId: user.userId,
      editedByDisplayName: user.displayName,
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
    const state = getDemoState();
    const m = state.councilMeetings.find((x) => x.id === meetingId);
    if (!m) throw new Error("Sitzung nicht gefunden.");
    const finalMd = (input.finalMarkdown ?? m.draftProtocolMarkdown ?? "").trim();
    if (!finalMd) throw new Error("Bitte zuerst einen Protokolltext erfassen.");

    const now = new Date().toISOString();
    m.protocolStatus = "Approved";
    m.approvedProtocolMarkdown = finalMd;
    m.draftProtocolMarkdown = finalMd;
    m.approvalNumber = input.approvalNumber.trim();
    m.protocolApprovedOn = input.approvedOn;
    m.approvedInMeetingNote = input.approvedInMeetingNote?.trim() || null;
    m.protocolApprovedAt = now;
    m.revisions = m.revisions ?? [];
    m.revisions.unshift({
      id: nextDemoId(state),
      councilMeetingId: m.id,
      markdownContent: finalMd,
      summary: `Protokoll abgenommen (${m.approvalNumber})`,
      isApprovalSnapshot: true,
      editedAt: now,
      editedByUserId: user.userId,
      editedByDisplayName: user.displayName,
    });
  }

  async getInvitations(user: CurrentUserContext): Promise<UserInvitation[]> {
    const state = getDemoState();
    if (user.isAdmin) {
      return [...state.invitations].sort((a, b) => b.createdAt.localeCompare(a.createdAt));
    }
    return state.invitations.filter(
      (i) => i.targetGroupId != null && isGroupLeader(state, i.targetGroupId, user)
    );
  }

  async getInvitationByToken(token: string): Promise<UserInvitation | null> {
    return getDemoState().invitations.find((i) => i.token === token) ?? null;
  }

  async createInvitation(
    input: { email: string; assignedRole: AppRole; targetGroupId?: number | null },
    user: CurrentUserContext
  ): Promise<UserInvitation> {
    const state = getDemoState();
    if (!user.isAdmin) {
      if (!input.targetGroupId || !isGroupLeader(state, input.targetGroupId, user)) {
        throw new Error("Keine Berechtigung zum Einladen.");
      }
      input.assignedRole = "Benutzer";
    }
    const token = Math.random().toString(36).slice(2) + Math.random().toString(36).slice(2);
    const grp = input.targetGroupId
      ? state.groups.find((g) => g.id === input.targetGroupId)
      : null;
    const inv: UserInvitation = {
      id: nextDemoId(state),
      email: input.email.trim().toLowerCase(),
      token,
      assignedRole: input.assignedRole,
      targetGroupId: input.targetGroupId ?? null,
      targetGroupName: grp?.name ?? null,
      invitedByDisplayName: user.displayName,
      createdAt: new Date().toISOString(),
      expiresAt: new Date(Date.now() + 14 * 86400 * 1000).toISOString(),
    };
    state.invitations.unshift(inv);
    state.outboxEmails.unshift({
      id: nextDemoId(state),
      toEmail: inv.email,
      subject: "Einladung ins Marienkirche Portal",
      htmlBody: `<p>Sie wurden eingeladen von ${user.displayName}.</p>`,
      actionUrl: `/einladung/${token}`,
      actionLabel: "Einladung annehmen",
      createdAt: new Date().toISOString(),
      deliveredViaSmtp: false,
    });
    return inv;
  }

  async revokeInvitation(id: number, user: CurrentUserContext): Promise<void> {
    const state = getDemoState();
    const inv = state.invitations.find((i) => i.id === id);
    if (!inv) return;
    if (
      !user.isAdmin &&
      (!inv.targetGroupId || !isGroupLeader(state, inv.targetGroupId, user))
    ) {
      throw new Error("Keine Berechtigung.");
    }
    state.invitations = state.invitations.filter((i) => i.id !== id);
  }

  async getOutboxEmails(user: CurrentUserContext): Promise<OutboxEmail[]> {
    if (!user.isAdmin) throw new Error("Nur für Admins zugänglich.");
    return [...getDemoState().outboxEmails].sort((a, b) =>
      b.createdAt.localeCompare(a.createdAt)
    );
  }

  async getOnboardingState(userId: string): Promise<UserOnboardingState> {
    const state = getDemoState();
    return (
      state.onboardingStates[userId] ?? {
        userId,
        status: "NotStarted",
        currentTopicKey: null,
        currentStepIndex: 0,
        completedTopicKeys: [],
        hideResumeBanner: false,
        updatedAt: new Date().toISOString(),
      }
    );
  }

  async saveOnboardingState(next: UserOnboardingState): Promise<void> {
    getDemoState().onboardingStates[next.userId] = {
      ...next,
      updatedAt: new Date().toISOString(),
    };
  }

  async exportAllDataForAdmin(user: CurrentUserContext): Promise<Record<string, unknown>> {
    if (!user.isAdmin) throw new Error("Nur Admins dürfen einen Gesamtexport erstellen.");
    const state = getDemoState();
    return {
      exportedAt: new Date().toISOString(),
      mode: "demo",
      groups: state.groups,
      worshipServices: state.worshipServices,
      calendarEvents: state.calendarEvents,
      wikiPages: state.wikiPages,
      tickets: state.tickets,
      councilMeetings: state.councilMeetings,
    };
  }
}
