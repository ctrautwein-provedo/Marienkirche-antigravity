import { describe, expect, it } from "vitest";
import {
  buildUserContext,
  canAccessChatChannel,
  canViewTicket,
  canViewWikiPage,
  MAX_REGISTRATION_NOTE_LENGTH,
  validateRegistrationDetails,
} from "@/lib/auth/permissions";
import { UserProfile } from "@/lib/types";

function makeProfile(roles: UserProfile["roles"], id = "u-1"): UserProfile {
  return {
    id,
    email: `${id}@example.de`,
    displayName: id,
    phoneVisibleToMembers: false,
    receiveTicketCommentEmails: true,
    isActive: true,
    approvalStatus: "Approved",
    registrationInterests: ["gemeindemitglied"],
    roles,
    createdAt: "2026-12-01T00:00:00.000Z",
  };
}

describe("Permissions & Isolation", () => {
  it("computes role capabilities without any CMS role", () => {
    const member = buildUserContext(makeProfile(["Benutzer"]));
    expect(member.isAdmin).toBe(false);
    expect(member.canPlanWorship).toBe(false);
    expect(member.canAccessKirchenvorstand).toBe(false);
    expect(member.canApproveRegistrations).toBe(false);

    const kv = buildUserContext(makeProfile(["Kirchenvorstand", "Benutzer"]));
    expect(kv.canAccessKirchenvorstand).toBe(true);
    expect(kv.canApproveRegistrations).toBe(true);
    expect(kv.isAdmin).toBe(false);

    const planner = buildUserContext(makeProfile(["GottesdienstPlaner"]));
    expect(planner.canPlanWorship).toBe(true);
    expect(planner.canAccessKirchenvorstand).toBe(false);
  });

  it("isolates KV-only and group-only wiki pages", () => {
    const member = buildUserContext(makeProfile(["Benutzer"], "u-mem"));
    const kv = buildUserContext(makeProfile(["Kirchenvorstand"], "u-kv"));
    const admin = buildUserContext(makeProfile(["Admin"], "u-admin"));

    const kvWiki = { groupId: null, isKirchenvorstandOnly: true };
    const groupWiki = { groupId: 2, isKirchenvorstandOnly: false };
    const publicWiki = { groupId: null, isKirchenvorstandOnly: false };

    expect(canViewWikiPage(publicWiki, member, new Set())).toBe(true);
    expect(canViewWikiPage(kvWiki, member, new Set())).toBe(false);
    expect(canViewWikiPage(kvWiki, kv, new Set())).toBe(true);
    expect(canViewWikiPage(kvWiki, admin, new Set())).toBe(true);

    expect(canViewWikiPage(groupWiki, member, new Set([1]))).toBe(false);
    expect(canViewWikiPage(groupWiki, member, new Set([2]))).toBe(true);
    expect(canViewWikiPage(groupWiki, admin, new Set())).toBe(true);
  });

  it("isolates private tickets and group/DM chat channels", () => {
    const alice = buildUserContext(makeProfile(["Benutzer"], "alice"));
    const bob = buildUserContext(makeProfile(["Benutzer"], "bob"));
    const admin = buildUserContext(makeProfile(["Admin"], "admin"));

    const privateTicket = {
      isPrivate: true,
      createdByUserId: "alice",
      assignedToUserId: null,
      assignedToGroupId: 5,
    };

    expect(canViewTicket(privateTicket, alice, new Set())).toBe(true);
    expect(canViewTicket(privateTicket, bob, new Set())).toBe(false);
    expect(canViewTicket(privateTicket, bob, new Set([5]))).toBe(true);
    expect(canViewTicket(privateTicket, admin, new Set())).toBe(true);

    const dmChannel = {
      groupId: null,
      isDirectMessage: true,
      participantOneId: "alice",
      participantTwoId: "bob",
    };
    const charlie = buildUserContext(makeProfile(["Benutzer"], "charlie"));
    expect(canAccessChatChannel(dmChannel, alice, new Set())).toBe(true);
    expect(canAccessChatChannel(dmChannel, charlie, new Set())).toBe(false);
  });

  it("validates registration interests and note length", () => {
    const invalidEmpty = validateRegistrationDetails([], "hello");
    expect(invalidEmpty.isValid).toBe(false);

    const invalidTooLong = validateRegistrationDetails(
      ["musik"],
      "a".repeat(MAX_REGISTRATION_NOTE_LENGTH + 1)
    );
    expect(invalidTooLong.isValid).toBe(false);

    const valid = validateRegistrationDetails(
      ["MUSIK", "unknown", "jg"],
      "  Ich singe im Chor  "
    );
    expect(valid.isValid).toBe(true);
    expect(valid.normalizedInterests).toEqual(["musik", "jg"]);
    expect(valid.normalizedNote).toBe("Ich singe im Chor");
  });
});
