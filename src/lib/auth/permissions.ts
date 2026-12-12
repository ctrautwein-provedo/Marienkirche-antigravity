import {
  APP_ROLES,
  AppRole,
  ChatChannel,
  CurrentUserContext,
  REGISTRATION_INTERESTS,
  SupportTicket,
  UserProfile,
  WikiPage,
} from "@/lib/types";

export const MAX_REGISTRATION_NOTE_LENGTH = 1000;

export function buildUserContext(profile: UserProfile): CurrentUserContext {
  const roles = profile.roles.length > 0 ? profile.roles : (["Benutzer"] as AppRole[]);
  const isAdmin = roles.includes("Admin");
  const canPlanWorship = isAdmin || roles.includes("GottesdienstPlaner");
  const canAccessKirchenvorstand = isAdmin || roles.includes("Kirchenvorstand");
  const isMitarbeiter = roles.includes("Mitarbeiter");
  const canApproveRegistrations =
    isAdmin || canAccessKirchenvorstand || isMitarbeiter;

  return {
    userId: profile.id,
    email: profile.email,
    displayName: profile.displayName || profile.email.split("@")[0] || "Mitglied",
    roles,
    isAdmin,
    canPlanWorship,
    canAccessKirchenvorstand,
    isMitarbeiter,
    canApproveRegistrations,
  };
}

export function canViewWikiPage(
  page: Pick<WikiPage, "groupId" | "isKirchenvorstandOnly">,
  user: CurrentUserContext,
  activeMemberGroupIds: ReadonlySet<number>
): boolean {
  if (user.isAdmin) return true;
  if (page.isKirchenvorstandOnly) {
    return user.canAccessKirchenvorstand;
  }
  if (page.groupId == null) return true;
  return activeMemberGroupIds.has(page.groupId);
}

export function canAccessChatChannel(
  channel: Pick<
    ChatChannel,
    "groupId" | "isDirectMessage" | "participantOneId" | "participantTwoId"
  >,
  user: CurrentUserContext,
  activeMemberGroupIds: ReadonlySet<number>
): boolean {
  if (channel.isDirectMessage) {
    return (
      channel.participantOneId === user.userId ||
      channel.participantTwoId === user.userId
    );
  }
  if (channel.groupId != null) {
    return user.isAdmin || activeMemberGroupIds.has(channel.groupId);
  }
  return true;
}

export function canViewTicket(
  ticket: Pick<
    SupportTicket,
    "isPrivate" | "createdByUserId" | "assignedToUserId" | "assignedToGroupId"
  >,
  user: CurrentUserContext,
  activeMemberGroupIds: ReadonlySet<number>
): boolean {
  if (!ticket.isPrivate || user.isAdmin) return true;
  if (ticket.createdByUserId === user.userId) return true;
  if (ticket.assignedToUserId === user.userId) return true;
  if (
    ticket.assignedToGroupId != null &&
    activeMemberGroupIds.has(ticket.assignedToGroupId)
  ) {
    return true;
  }
  return false;
}

export function normalizeRegistrationInterests(keys: readonly string[] | null | undefined): string[] {
  if (!keys || keys.length === 0) return [];
  const selected = new Set(keys.map((k) => k.trim().toLowerCase()).filter(Boolean));
  return REGISTRATION_INTERESTS.filter((opt) => selected.has(opt.key)).map(
    (opt) => opt.key
  );
}

export function validateRegistrationDetails(
  selectedInterestKeys: readonly string[] | null | undefined,
  note: string | null | undefined
): {
  isValid: boolean;
  errorMessage: string | null;
  normalizedInterests: string[];
  normalizedNote: string | null;
} {
  const normalizedInterests = normalizeRegistrationInterests(selectedInterestKeys);
  if (normalizedInterests.length === 0) {
    return {
      isValid: false,
      errorMessage: "Bitte wählen Sie mindestens ein Interessensfeld aus.",
      normalizedInterests: [],
      normalizedNote: null,
    };
  }

  const trimmed = note?.trim() || null;
  if (trimmed && trimmed.length > MAX_REGISTRATION_NOTE_LENGTH) {
    return {
      isValid: false,
      errorMessage: `Das Freitextfeld darf maximal ${MAX_REGISTRATION_NOTE_LENGTH} Zeichen lang sein.`,
      normalizedInterests: [],
      normalizedNote: null,
    };
  }

  return {
    isValid: true,
    errorMessage: null,
    normalizedInterests,
    normalizedNote: trimmed,
  };
}

export function getInterestLabels(keys: readonly string[]): string[] {
  const map = new Map(REGISTRATION_INTERESTS.map((o) => [o.key, o.label]));
  return keys.map((k) => map.get(k) ?? k);
}

export function isValidAppRole(role: string): role is AppRole {
  return (APP_ROLES as readonly string[]).includes(role);
}
