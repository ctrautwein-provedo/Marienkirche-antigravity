"use client";

import {
  Archive,
  BookOpen,
  Calendar,
  CheckCircle2,
  ChevronRight,
  ClipboardList,
  FileCheck2,
  Landmark,
  Lock,
  MapPin,
  Plus,
  Users,
} from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useMemo, useState } from "react";
import {
  claimCouncilTaskAction,
  releaseCouncilTaskAction,
  saveCouncilMeetingAction,
} from "@/app/actions/portal";
import { Avatar } from "@/components/ui/Avatar";
import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Card } from "@/components/ui/Card";
import { FilterBar, SegmentedControl } from "@/components/ui/FilterBar";
import { FieldLabel, Input, Select, Textarea } from "@/components/ui/FormControls";
import { IconTile } from "@/components/ui/IconTile";
import { Modal } from "@/components/ui/Modal";
import { PageHeader } from "@/components/ui/PageHeader";
import { formatFullGermanDateTime } from "@/lib/format";
import {
  CouncilMeeting,
  CurrentUserContext,
  SupportTicket,
  UserProfile,
  WikiPage,
} from "@/lib/types";

function parseAgendaTops(agendaMarkdown?: string | null): string[] {
  if (!agendaMarkdown) return [];
  const lines = agendaMarkdown
    .split(/\r?\n/)
    .map((l) => l.trim())
    .filter(Boolean);
  const items: string[] = [];
  for (const line of lines) {
    if (line.startsWith("#")) {
      const cleaned = line.replace(/^#+\s*/, "").trim();
      if (cleaned && !/^tagesordnung$/i.test(cleaned)) {
        items.push(cleaned);
      }
      continue;
    }
    const listMatch = line.match(/^(?:[-*]|\d+[.)])\s+(.*)$/);
    if (listMatch && listMatch[1].trim()) {
      items.push(listMatch[1].replace(/\*\*/g, "").trim());
    }
  }
  return items.slice(0, 6);
}

export function CouncilClient({
  user,
  meetings,
  kvWikis,
  kvMembers,
  openTasks = [],
}: {
  user: CurrentUserContext;
  meetings: CouncilMeeting[];
  kvWikis: WikiPage[];
  kvMembers: UserProfile[];
  openTasks?: SupportTicket[];
}) {
  const router = useRouter();
  const [tab, setTab] = useState<"meetings" | "protocols">("meetings");
  const [modalOpen, setModalOpen] = useState(false);

  const [title, setTitle] = useState("");
  const [datePart, setDatePart] = useState("2027-02-11");
  const [startTime, setStartTime] = useState("19:00");
  const [endTime, setEndTime] = useState("21:00");
  const [location, setLocation] = useState("Pfarrhaus, Dorstigstraße 5");
  const [agenda, setAgenda] = useState("");
  const [minuteTakerId, setMinuteTakerId] = useState("");
  const [devotionId, setDevotionId] = useState("");
  const [devotionTopic, setDevotionTopic] = useState("");

  const todayStr = new Date().toISOString().slice(0, 10);
  const approvedProtocols = useMemo(
    () => meetings.filter((m) => m.protocolStatus === "Approved"),
    [meetings]
  );

  const nextMeeting = useMemo(() => {
    const upcoming = [...meetings]
      .filter((m) => m.startLocal.slice(0, 10) >= todayStr && m.protocolStatus !== "Approved")
      .sort((a, b) => a.startLocal.localeCompare(b.startLocal));
    return upcoming[0] ?? meetings[0] ?? null;
  }, [meetings, todayStr]);

  const nextMeetingTops = useMemo(
    () => parseAgendaTops(nextMeeting?.agendaMarkdown),
    [nextMeeting]
  );

  const openCouncilSlots = useMemo(() => {
    const list: Array<{ meeting: CouncilMeeting; task: "Protokollant" | "Andacht" }> = [];
    for (const m of meetings) {
      if (m.protocolStatus === "Approved") continue;
      if (!m.minuteTakerUserId) list.push({ meeting: m, task: "Protokollant" });
      if (!m.devotionUserId) list.push({ meeting: m, task: "Andacht" });
    }
    return list;
  }, [meetings]);

  async function handleCreateMeeting(e: React.FormEvent) {
    e.preventDefault();
    const res = await saveCouncilMeetingAction({
      title,
      startLocal: `${datePart}T${startTime}:00`,
      endLocal: `${datePart}T${endTime}:00`,
      location,
      agendaMarkdown: agenda,
      minuteTakerUserId: minuteTakerId || null,
      devotionUserId: devotionId || null,
      devotionTopic,
    });
    if (res.ok && res.data) {
      setModalOpen(false);
      router.push(`/kirchenvorstand/${res.data}`);
    }
  }

  return (
    <div className="space-y-6">
      <PageHeader
        overline="Leitung · Vertraulich"
        title="Kirchenvorstand"
        subtitle="Sitzungen, Tagesordnungen, Protokoll-Workflow und vertrauliche KV-Dokumente."
        actions={
          <Button size="md" onClick={() => setModalOpen(true)}>
            <Plus className="w-4 h-4" />
            <span>Neue KV-Sitzung</span>
          </Button>
        }
      />

      {/* 2-Column Editorial Layout (7 / 5) */}
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-6 items-start">
        {/* Left Main Column (7 cols) */}
        <div className="lg:col-span-7 space-y-6">
          {/* Featured Next KV-Sitzung */}
          {nextMeeting && (
            <Card variant="hero" padding="lg" className="space-y-4">
              <div className="flex flex-wrap items-start justify-between gap-3">
                <div>
                  <div className="flex flex-wrap items-center gap-2 mb-1.5">
                    <Badge variant="gold">Nächste Sitzung</Badge>
                    <Badge
                      variant={
                        nextMeeting.protocolStatus === "Approved"
                          ? "success"
                          : nextMeeting.protocolStatus === "Draft"
                          ? "primary"
                          : "neutral"
                      }
                    >
                      {nextMeeting.protocolStatus === "Approved"
                        ? `Abgenommen (${nextMeeting.approvalNumber})`
                        : nextMeeting.protocolStatus === "Draft"
                        ? "Entwurf"
                        : "Geplant"}
                    </Badge>
                  </div>
                  <h2 className="text-xl font-bold text-[var(--text-main)]">
                    {nextMeeting.title}
                  </h2>
                  <div className="flex flex-wrap items-center gap-x-4 gap-y-1 text-xs text-[var(--text-muted)] mt-1.5">
                    <span className="inline-flex items-center gap-1.5">
                      <Calendar className="w-3.5 h-3.5 text-[var(--brand-primary-text)]" />
                      {formatFullGermanDateTime(nextMeeting.startLocal)}
                    </span>
                    <span className="inline-flex items-center gap-1.5">
                      <MapPin className="w-3.5 h-3.5 text-[var(--brand-accent)]" />
                      {nextMeeting.location}
                    </span>
                  </div>
                </div>

                <Link href={`/kirchenvorstand/${nextMeeting.id}`}>
                  <Button variant="outline" size="sm">
                    <span>Sitzung öffnen</span>
                    <ChevronRight className="w-3.5 h-3.5" />
                  </Button>
                </Link>
              </div>

              {/* Numbered Agenda TOPs */}
              <div className="rounded-xl bg-[var(--bg-surface)]/85 border border-[var(--border-soft)] p-4 space-y-2.5">
                <div className="text-[11px] font-bold uppercase tracking-[0.07em] text-[var(--text-muted)]">
                  Tagesordnungspunkte
                </div>
                {nextMeetingTops.length > 0 ? (
                  <div className="divide-y divide-[var(--border-soft)]">
                    {nextMeetingTops.map((top, idx) => (
                      <div key={idx} className="py-2 first:pt-0 last:pb-0 flex items-start gap-3 text-xs">
                        <span className="inline-flex items-center justify-center w-6 h-6 rounded-lg bg-[var(--brand-primary-soft)] text-[var(--brand-primary-text)] font-bold text-[11px] shrink-0">
                          {String(idx + 1).padStart(2, "0")}
                        </span>
                        <span className="text-sm font-medium text-[var(--text-main)] pt-0.5">
                          {top}
                        </span>
                      </div>
                    ))}
                  </div>
                ) : (
                  <p className="text-xs text-[var(--text-muted)]">
                    Noch keine strukturierten Tagesordnungspunkte hinterlegt.
                  </p>
                )}
              </div>

              {/* Protokollant & Andacht slots */}
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                <div className="flex items-center justify-between gap-2 p-3 rounded-xl bg-[var(--bg-surface)]/85 border border-[var(--border-soft)]">
                  <div>
                    <div className="text-[11px] font-semibold text-[var(--text-muted)]">
                      Protokollant
                    </div>
                    <div className="text-sm font-semibold text-[var(--text-main)]">
                      {nextMeeting.minuteTakerDisplayName ?? "Noch offen"}
                    </div>
                  </div>
                  {!nextMeeting.minuteTakerUserId ? (
                    <Button
                      size="sm"
                      onClick={async () => {
                        await claimCouncilTaskAction(nextMeeting.id, "Protokollant");
                        router.refresh();
                      }}
                    >
                      Übernehmen
                    </Button>
                  ) : (
                    (nextMeeting.minuteTakerUserId === user.userId || user.isAdmin) && (
                      <Button
                        size="sm"
                        variant="outline"
                        onClick={async () => {
                          await releaseCouncilTaskAction(nextMeeting.id, "Protokollant");
                          router.refresh();
                        }}
                      >
                        Freigeben
                      </Button>
                    )
                  )}
                </div>

                <div className="flex items-center justify-between gap-2 p-3 rounded-xl bg-[var(--bg-surface)]/85 border border-[var(--border-soft)]">
                  <div>
                    <div className="text-[11px] font-semibold text-[var(--text-muted)]">
                      Andacht {nextMeeting.devotionTopic ? `(${nextMeeting.devotionTopic})` : ""}
                    </div>
                    <div className="text-sm font-semibold text-[var(--text-main)]">
                      {nextMeeting.devotionDisplayName ?? "Noch offen"}
                    </div>
                  </div>
                  {!nextMeeting.devotionUserId ? (
                    <Button
                      size="sm"
                      onClick={async () => {
                        await claimCouncilTaskAction(nextMeeting.id, "Andacht");
                        router.refresh();
                      }}
                    >
                      Übernehmen
                    </Button>
                  ) : (
                    (nextMeeting.devotionUserId === user.userId || user.isAdmin) && (
                      <Button
                        size="sm"
                        variant="outline"
                        onClick={async () => {
                          await releaseCouncilTaskAction(nextMeeting.id, "Andacht");
                          router.refresh();
                        }}
                      >
                        Freigeben
                      </Button>
                    )
                  )}
                </div>
              </div>
            </Card>
          )}

          {/* Switcher between all meetings and approved protocols */}
          <FilterBar>
            <SegmentedControl
              value={tab}
              onChange={setTab}
              options={[
                {
                  value: "meetings",
                  label: "Alle Sitzungen",
                  icon: <Landmark className="w-3.5 h-3.5" />,
                  count: meetings.length,
                },
                {
                  value: "protocols",
                  label: "Beschlussprotokolle",
                  icon: <Archive className="w-3.5 h-3.5" />,
                  count: approvedProtocols.length,
                },
              ]}
            />
          </FilterBar>

          {tab === "meetings" ? (
            <div className="space-y-3">
              {meetings.map((m) => (
                <Card key={m.id} interactive padding="sm">
                  <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
                    <div className="min-w-0 space-y-1">
                      <div className="flex flex-wrap items-center gap-2">
                        <Badge
                          variant={
                            m.protocolStatus === "Approved"
                              ? "success"
                              : m.protocolStatus === "Draft"
                              ? "gold"
                              : "neutral"
                          }
                        >
                          {m.protocolStatus === "Approved"
                            ? `Abgenommen (${m.approvalNumber})`
                            : m.protocolStatus === "Draft"
                            ? "Vorläufiges Protokoll"
                            : "Geplant"}
                        </Badge>
                        <span className="text-xs text-[var(--text-muted)]">
                          {formatFullGermanDateTime(m.startLocal)}
                        </span>
                      </div>
                      <Link
                        href={`/kirchenvorstand/${m.id}`}
                        className="text-base font-bold text-[var(--text-main)] hover:text-[var(--brand-primary-text)] block truncate"
                      >
                        {m.title}
                      </Link>
                      <div className="text-xs text-[var(--text-muted)]">
                        {m.location} · Protokoll: {m.minuteTakerDisplayName ?? "offen"} · Andacht:{" "}
                        {m.devotionDisplayName ?? "offen"}
                      </div>
                    </div>

                    <Link href={`/kirchenvorstand/${m.id}`} className="shrink-0">
                      <Button variant="outline" size="sm">
                        <span>Öffnen</span>
                        <ChevronRight className="w-3.5 h-3.5" />
                      </Button>
                    </Link>
                  </div>
                </Card>
              ))}
            </div>
          ) : (
            <div className="space-y-3">
              {approvedProtocols.map((m) => (
                <Link key={m.id} href={`/kirchenvorstand/${m.id}`} className="block group">
                  <Card interactive padding="sm" className="flex items-center justify-between gap-4">
                    <div className="flex items-center gap-3 min-w-0">
                      <IconTile size="sm" tone="success">
                        <FileCheck2 className="w-4 h-4" />
                      </IconTile>
                      <div className="min-w-0">
                        <div className="text-sm font-bold text-[var(--text-main)] group-hover:text-[var(--brand-primary-text)] truncate">
                          {m.title}
                        </div>
                        <div className="text-xs text-[var(--text-muted)] truncate">
                          {m.approvalNumber} · Abgenommen am {m.protocolApprovedOn} ·{" "}
                          {m.approvedInMeetingNote}
                        </div>
                      </div>
                    </div>
                    <ChevronRight className="w-4 h-4 text-[var(--text-muted)] shrink-0" />
                  </Card>
                </Link>
              ))}
            </div>
          )}
        </div>

        {/* Right Editorial Sidebar (5 cols) */}
        <div className="lg:col-span-5 space-y-6">
          {/* Offene Vorstandsaufgaben */}
          <Card>
            <div className="flex items-center justify-between gap-2 mb-3.5">
              <div className="flex items-center gap-2.5">
                <IconTile size="sm" tone="accent">
                  <ClipboardList className="w-4 h-4" />
                </IconTile>
                <h2 className="text-base font-bold text-[var(--text-main)]">
                  Offene Vorstandsaufgaben
                </h2>
              </div>
              <Badge variant="accent">
                {openCouncilSlots.length + openTasks.length}
              </Badge>
            </div>

            {openCouncilSlots.length === 0 && openTasks.length === 0 ? (
              <div className="py-3 text-xs text-[var(--text-muted)] flex items-center gap-2">
                <CheckCircle2 className="w-4 h-4 text-[var(--success)]" />
                <span>Keine offenen Aufgaben im Vorstand.</span>
              </div>
            ) : (
              <div className="divide-y divide-[var(--border-soft)]">
                {openCouncilSlots.slice(0, 3).map(({ meeting, task }) => (
                  <div
                    key={`${meeting.id}-${task}`}
                    className="py-2.5 first:pt-0 flex items-center justify-between gap-2"
                  >
                    <div className="min-w-0">
                      <div className="text-xs font-bold text-[var(--text-main)] truncate">
                        {task} für {meeting.title}
                      </div>
                      <div className="text-[11px] text-[var(--text-muted)]">
                        {formatFullGermanDateTime(meeting.startLocal)}
                      </div>
                    </div>
                    <Button
                      size="sm"
                      variant="soft"
                      onClick={async () => {
                        await claimCouncilTaskAction(meeting.id, task);
                        router.refresh();
                      }}
                    >
                      Übernehmen
                    </Button>
                  </div>
                ))}

                {openTasks.slice(0, 4).map((t) => (
                  <Link
                    key={t.id}
                    href={`/tickets/${t.id}`}
                    className="py-2.5 last:pb-0 flex items-center justify-between gap-2 group"
                  >
                    <div className="min-w-0">
                      <div className="text-xs font-semibold text-[var(--text-main)] group-hover:text-[var(--brand-primary-text)] truncate">
                        #{t.id} {t.title}
                      </div>
                      <div className="text-[11px] text-[var(--text-muted)]">
                        {t.assignedToDisplayName ?? t.assignedToGroupName ?? "Unzugewiesen"}
                      </div>
                    </div>
                    <Badge variant={t.priority === "High" ? "accent" : "neutral"}>
                      {t.priority === "High" ? "Dringend" : t.type}
                    </Badge>
                  </Link>
                ))}
              </div>
            )}
          </Card>

          {/* Vertrauliches KV-Wiki & Dokumente */}
          <Card>
            <div className="flex items-center justify-between gap-2 mb-3.5">
              <div className="flex items-center gap-2.5">
                <IconTile size="sm" tone="gold">
                  <BookOpen className="w-4 h-4" />
                </IconTile>
                <h2 className="text-base font-bold text-[var(--text-main)]">
                  KV-Protokolle &amp; Dokumente
                </h2>
              </div>
              <Badge variant="neutral">{kvWikis.length}</Badge>
            </div>

            {kvWikis.length === 0 ? (
              <p className="text-xs text-[var(--text-muted)]">
                Keine vertraulichen KV-Dokumente hinterlegt.
              </p>
            ) : (
              <div className="space-y-2">
                {kvWikis.map((w) => (
                  <Link
                    key={w.id}
                    href={`/wiki/${w.slug}`}
                    className="flex items-center justify-between gap-2.5 p-2.5 rounded-xl border border-[var(--border-soft)] hover:border-[var(--brand-primary)]/50 hover:bg-[var(--bg-subtle)]/70 transition-colors group"
                  >
                    <div className="flex items-center gap-2.5 min-w-0">
                      <Lock className="w-3.5 h-3.5 text-[var(--brand-accent)] shrink-0" />
                      <div className="min-w-0">
                        <div className="text-xs font-bold text-[var(--text-main)] group-hover:text-[var(--brand-primary-text)] truncate">
                          {w.title}
                        </div>
                        <div className="text-[11px] text-[var(--text-muted)]">
                          {w.category}
                        </div>
                      </div>
                    </div>
                    <ChevronRight className="w-3.5 h-3.5 text-[var(--text-muted)] shrink-0" />
                  </Link>
                ))}
              </div>
            )}
          </Card>

          {/* Kirchenvorstand-Mitglieder */}
          <Card>
            <div className="flex items-center justify-between gap-2 mb-3.5">
              <div className="flex items-center gap-2.5">
                <IconTile size="sm" tone="primary">
                  <Users className="w-4 h-4" />
                </IconTile>
                <h2 className="text-base font-bold text-[var(--text-main)]">
                  Kirchenvorstand ({kvMembers.length})
                </h2>
              </div>
            </div>

            <div className="divide-y divide-[var(--border-soft)]">
              {kvMembers.map((m) => (
                <div
                  key={m.id}
                  className="py-2 first:pt-0 last:pb-0 flex items-center justify-between gap-2.5"
                >
                  <div className="flex items-center gap-2.5 min-w-0">
                    <Avatar name={m.displayName} size="sm" />
                    <div className="min-w-0">
                      <div className="text-xs font-bold text-[var(--text-main)] truncate">
                        {m.displayName}
                      </div>
                      <div className="text-[11px] text-[var(--text-muted)] truncate">
                        {m.roles.filter((r) => r !== "Benutzer").join(" · ")}
                      </div>
                    </div>
                  </div>
                </div>
              ))}
            </div>
          </Card>
        </div>
      </div>

      <Modal
        open={modalOpen}
        onClose={() => setModalOpen(false)}
        title="Neue KV-Sitzung anlegen"
      >
        <form onSubmit={handleCreateMeeting} className="space-y-3.5">
          <div>
            <FieldLabel>Sitzungstitel *</FieldLabel>
            <Input
              type="text"
              required
              value={title}
              onChange={(e) => setTitle(e.target.value)}
              placeholder="z. B. Ordentliche KV-Sitzung Februar 2027"
            />
          </div>

          <div className="grid grid-cols-3 gap-2">
            <div>
              <FieldLabel>Datum</FieldLabel>
              <Input
                type="date"
                required
                value={datePart}
                onChange={(e) => setDatePart(e.target.value)}
              />
            </div>
            <div>
              <FieldLabel>Beginn</FieldLabel>
              <Input
                type="time"
                required
                value={startTime}
                onChange={(e) => setStartTime(e.target.value)}
              />
            </div>
            <div>
              <FieldLabel>Ende</FieldLabel>
              <Input
                type="time"
                required
                value={endTime}
                onChange={(e) => setEndTime(e.target.value)}
              />
            </div>
          </div>

          <div>
            <FieldLabel>Ort</FieldLabel>
            <Input
              type="text"
              value={location}
              onChange={(e) => setLocation(e.target.value)}
            />
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <div>
              <FieldLabel>Protokollant (optional)</FieldLabel>
              <Select
                value={minuteTakerId}
                onChange={(e) => setMinuteTakerId(e.target.value)}
              >
                <option value="">– Offen –</option>
                {kvMembers.map((m) => (
                  <option key={m.id} value={m.id}>
                    {m.displayName}
                  </option>
                ))}
              </Select>
            </div>
            <div>
              <FieldLabel>Andacht (optional)</FieldLabel>
              <Select
                value={devotionId}
                onChange={(e) => setDevotionId(e.target.value)}
              >
                <option value="">– Offen –</option>
                {kvMembers.map((m) => (
                  <option key={m.id} value={m.id}>
                    {m.displayName}
                  </option>
                ))}
              </Select>
            </div>
          </div>

          <div>
            <FieldLabel>Andacht-Thema / Bibeltext</FieldLabel>
            <Input
              type="text"
              value={devotionTopic}
              onChange={(e) => setDevotionTopic(e.target.value)}
            />
          </div>

          <div>
            <FieldLabel>Tagesordnung (Markdown)</FieldLabel>
            <Textarea
              rows={4}
              value={agenda}
              onChange={(e) => setAgenda(e.target.value)}
              className="font-mono"
            />
          </div>

          <div className="flex justify-end gap-2 pt-2 border-t border-[var(--border-soft)]">
            <Button type="button" variant="outline" onClick={() => setModalOpen(false)}>
              Abbrechen
            </Button>
            <Button type="submit">Sitzung anlegen</Button>
          </div>
        </form>
      </Modal>
    </div>
  );
}
