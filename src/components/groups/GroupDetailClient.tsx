"use client";

import {
  BookOpen,
  Calendar,
  Check,
  Clock,
  Crown,
  Link2,
  MapPin,
  MessageSquare,
  ShieldCheck,
  UserMinus,
  Users,
  X,
} from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import {
  approveMembershipAction,
  createInvitationAction,
  joinGroupAction,
  leaveGroupAction,
  removeMembershipAction,
  setGroupMemberRoleAction,
} from "@/app/actions/portal";
import { Avatar } from "@/components/ui/Avatar";
import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Card } from "@/components/ui/Card";
import { FilterBar, SegmentedControl } from "@/components/ui/FilterBar";
import { Input } from "@/components/ui/FormControls";
import { PageHeader } from "@/components/ui/PageHeader";
import { formatFullGermanDateTime } from "@/lib/format";
import {
  CalendarEvent,
  CurrentUserContext,
  ParishGroupWithMembers,
  WikiPage,
} from "@/lib/types";

export function GroupDetailClient({
  user,
  group,
  events,
  wikis,
  chatChannelId,
}: {
  user: CurrentUserContext;
  group: ParishGroupWithMembers;
  events: CalendarEvent[];
  wikis: WikiPage[];
  chatChannelId: number | null;
}) {
  const router = useRouter();
  const [tab, setTab] = useState<"members" | "events" | "wiki">("members");
  const [inviteEmail, setInviteEmail] = useState("");
  const [inviteLink, setInviteLink] = useState<string | null>(null);
  const [feedback, setFeedback] = useState<string | null>(null);

  const myMem = group.memberships.find((m) => m.userId === user.userId);
  const isLeader =
    user.isAdmin || (myMem?.status === "Active" && myMem.role === "Leader");
  const activeMembers = group.memberships.filter((m) => m.status === "Active");
  const pendingMembers = group.memberships.filter((m) => m.status === "Pending");

  async function handleInvite(e: React.FormEvent) {
    e.preventDefault();
    if (!inviteEmail.trim()) return;
    const res = await createInvitationAction({
      email: inviteEmail,
      assignedRole: "Benutzer",
      targetGroupId: group.id,
    });
    if (!res.ok) {
      setFeedback(res.error);
      return;
    }
    setInviteEmail("");
    setInviteLink(`${window.location.origin}/einladung/${res.data}`);
    setFeedback("Einladungslink erstellt!");
  }

  return (
    <div className="space-y-6">
      <PageHeader
        backHref="/gruppen"
        backLabel="Alle Gruppen & Kreise"
        overline={group.category}
        title={group.name}
        subtitle={group.description}
        actions={
          <>
            {chatChannelId && (myMem?.status === "Active" || user.isAdmin) && (
              <Link href={`/chat?channel=${chatChannelId}`}>
                <Button size="md">
                  <MessageSquare className="w-4 h-4" />
                  <span>Gruppenchat</span>
                </Button>
              </Link>
            )}

            {!myMem && group.joinMode !== "InviteOnly" && (
              <Button
                size="md"
                variant="outline"
                onClick={async () => {
                  await joinGroupAction(group.id);
                  router.refresh();
                }}
              >
                {group.joinMode === "Open" ? "Gruppe beitreten" : "Beitritt anfragen"}
              </Button>
            )}

            {myMem?.status === "Active" && (
              <Button
                size="md"
                variant="outline"
                onClick={async () => {
                  await leaveGroupAction(group.id);
                  router.refresh();
                }}
              >
                Gruppe verlassen
              </Button>
            )}
          </>
        }
      />

      <Card variant="hero" padding="md">
        <div className="flex flex-wrap items-center justify-between gap-4">
          <div className="flex flex-wrap gap-x-5 gap-y-2 text-xs text-[var(--text-main)] font-medium">
            {group.regularScheduleText && (
              <span className="inline-flex items-center gap-1.5">
                <Clock className="w-4 h-4 text-[var(--brand-primary-text)]" />
                {group.regularScheduleText}
              </span>
            )}
            {group.meetingPlace && (
              <span className="inline-flex items-center gap-1.5">
                <MapPin className="w-4 h-4 text-[var(--brand-accent)]" />
                {group.meetingPlace}
              </span>
            )}
          </div>
          <div className="flex flex-wrap items-center gap-2">
            <Badge variant="primary">{activeMembers.length} Mitglieder</Badge>
            <Badge variant="neutral">
              {group.joinMode === "Open"
                ? "Offene Gruppe"
                : group.joinMode === "RequestToJoin"
                ? "Beitritt auf Anfrage"
                : "Nur auf Einladung"}
            </Badge>
          </div>
        </div>
      </Card>

      {feedback && (
        <div className="px-4 py-3 rounded-[14px] bg-[var(--success-soft)] text-[var(--success)] text-sm font-medium">
          {feedback}
        </div>
      )}

      {/* Framed Stitch Segmented Tabs */}
      <FilterBar>
        <SegmentedControl
          value={tab}
          onChange={setTab}
          options={[
            {
              value: "members",
              label: "Mitglieder",
              icon: <Users className="w-3.5 h-3.5" />,
              count: activeMembers.length,
            },
            {
              value: "events",
              label: "Termine",
              icon: <Calendar className="w-3.5 h-3.5" />,
              count: events.length,
            },
            {
              value: "wiki",
              label: "Wiki & Listen",
              icon: <BookOpen className="w-3.5 h-3.5" />,
              count: wikis.length,
            },
          ]}
        />
      </FilterBar>

      {tab === "members" && (
        <div className="space-y-5">
          {isLeader && pendingMembers.length > 0 && (
            <Card>
              <h2 className="text-sm font-bold mb-3">
                Offene Beitrittsanfragen ({pendingMembers.length})
              </h2>
              <div className="divide-y divide-[var(--border-soft)]">
                {pendingMembers.map((m) => (
                  <div key={m.id} className="py-2.5 flex items-center justify-between gap-3">
                    <div className="flex items-center gap-3">
                      <Avatar name={m.userDisplayName ?? "M"} size="sm" />
                      <div>
                        <div className="text-sm font-semibold">{m.userDisplayName}</div>
                        <div className="text-xs text-[var(--text-muted)]">{m.userEmail}</div>
                      </div>
                    </div>
                    <div className="flex items-center gap-2">
                      <Button
                        size="sm"
                        onClick={async () => {
                          await approveMembershipAction(group.id, m.userId);
                          router.refresh();
                        }}
                      >
                        <Check className="w-3.5 h-3.5" /> Bestätigen
                      </Button>
                      <Button
                        size="sm"
                        variant="outline"
                        onClick={async () => {
                          await removeMembershipAction(group.id, m.userId);
                          router.refresh();
                        }}
                      >
                        <X className="w-3.5 h-3.5" /> Ablehnen
                      </Button>
                    </div>
                  </div>
                ))}
              </div>
            </Card>
          )}

          <Card>
            <h2 className="text-sm font-bold mb-3">Aktive Mitglieder</h2>
            <div className="divide-y divide-[var(--border-soft)]">
              {activeMembers.map((m) => (
                <div key={m.id} className="py-2.5 flex items-center justify-between gap-3">
                  <div className="flex items-center gap-3 min-w-0">
                    <Avatar name={m.userDisplayName ?? "M"} size="sm" />
                    <div className="min-w-0">
                      <div className="flex items-center gap-2">
                        <span className="text-sm font-semibold truncate">
                          {m.userDisplayName}
                        </span>
                        {m.role === "Leader" && (
                          <Badge variant="gold">
                            <Crown className="w-3 h-3" /> Leitung
                          </Badge>
                        )}
                      </div>
                    </div>
                  </div>
                  {isLeader && m.userId !== user.userId && (
                    <div className="flex items-center gap-1.5">
                      <Button
                        size="sm"
                        variant="outline"
                        onClick={async () => {
                          await setGroupMemberRoleAction(
                            group.id,
                            m.userId,
                            m.role === "Leader" ? "Member" : "Leader"
                          );
                          router.refresh();
                        }}
                      >
                        <ShieldCheck className="w-3.5 h-3.5" />
                        <span>{m.role === "Leader" ? "Als Mitglied" : "Als Leitung"}</span>
                      </Button>
                      <Button
                        size="sm"
                        variant="ghost"
                        aria-label="Mitglied entfernen"
                        onClick={async () => {
                          await removeMembershipAction(group.id, m.userId);
                          router.refresh();
                        }}
                      >
                        <UserMinus className="w-3.5 h-3.5 text-[var(--danger)]" />
                      </Button>
                    </div>
                  )}
                </div>
              ))}
            </div>
          </Card>

          {isLeader && (
            <Card>
              <h2 className="text-sm font-bold mb-2">Mitglied in diese Gruppe einladen</h2>
              <form onSubmit={handleInvite} className="flex flex-col sm:flex-row gap-2">
                <Input
                  type="email"
                  required
                  value={inviteEmail}
                  onChange={(e) => setInviteEmail(e.target.value)}
                  placeholder="E-Mail-Adresse eingeben…"
                  className="flex-1"
                />
                <Button type="submit" size="md">
                  <Link2 className="w-4 h-4" />
                  <span>Einladungslink erzeugen</span>
                </Button>
              </form>
              {inviteLink && (
                <div className="mt-3 p-2.5 rounded-lg bg-[var(--bg-subtle)] text-xs break-all font-mono">
                  {inviteLink}
                </div>
              )}
            </Card>
          )}
        </div>
      )}

      {tab === "events" && (
        <Card>
          {events.length === 0 ? (
            <p className="text-sm text-[var(--text-muted)]">
              Noch keine Gruppentermine eingetragen.
            </p>
          ) : (
            <div className="divide-y divide-[var(--border-soft)]">
              {events.map((ev) => (
                <div key={ev.id} className="py-3 first:pt-0 last:pb-0">
                  <div className="flex items-center justify-between gap-2">
                    <span className="text-sm font-bold">{ev.title}</span>
                    <Badge variant="primary">{ev.recurrencePattern === "None" ? "Einmalig" : "Serie"}</Badge>
                  </div>
                  <div className="text-xs text-[var(--text-muted)] mt-0.5">
                    {formatFullGermanDateTime(ev.startLocal)} · {ev.location}
                  </div>
                  {ev.description && (
                    <p className="text-xs text-[var(--text-muted)] mt-1">{ev.description}</p>
                  )}
                </div>
              ))}
            </div>
          )}
        </Card>
      )}

      {tab === "wiki" && (
        <Card>
          {wikis.length === 0 ? (
            <p className="text-sm text-[var(--text-muted)]">
              Noch keine Gruppen-Wikis vorhanden.{" "}
              <Link href="/wiki" className="text-[var(--brand-primary)] font-semibold hover:underline">
                Im Wiki erstellen →
              </Link>
            </p>
          ) : (
            <div className="divide-y divide-[var(--border-soft)]">
              {wikis.map((w) => (
                <Link
                  key={w.id}
                  href={`/wiki/${w.slug}`}
                  className="py-3 first:pt-0 last:pb-0 flex items-center justify-between hover:text-[var(--brand-primary)]"
                >
                  <div>
                    <div className="text-sm font-bold">{w.title}</div>
                    <div className="text-xs text-[var(--text-muted)]">{w.category}</div>
                  </div>
                  {w.enableBuffetList && <Badge variant="gold">Mitbringliste</Badge>}
                </Link>
              ))}
            </div>
          )}
        </Card>
      )}
    </div>
  );
}
