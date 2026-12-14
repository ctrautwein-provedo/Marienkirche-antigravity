"use client";

import {
  ArrowRight,
  Calendar,
  Check,
  ChevronRight,
  Coffee,
  Download,
  Droplets,
  HandHeart,
  Landmark,
  Leaf,
  Loader2,
  MapPin,
  Music,
  Plus,
  Sparkles,
  UserCheck,
  Users,
  Utensils,
  Wine,
} from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState, useTransition } from "react";
import {
  claimCouncilTaskAction,
  selfSignupWorshipAction,
  updateTicketAction,
} from "@/app/actions/portal";
import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Card } from "@/components/ui/Card";
import { IconTile, type IconTileTone } from "@/components/ui/IconTile";
import { PageHeader } from "@/components/ui/PageHeader";
import { formatServiceRoleName } from "@/lib/calendar/recurrence";
import { DashboardSnapshot } from "@/lib/data/types";
import { formatLocalDateParts, formatShortGermanDateTime } from "@/lib/format";
import { CurrentUserContext, GroupCategory, TicketPriority } from "@/lib/types";

function priorityBadge(p: TicketPriority) {
  if (p === "High") return <Badge variant="accent">Hoch</Badge>;
  if (p === "Medium") return <Badge variant="gold">Mittel</Badge>;
  return <Badge variant="primary">Niedrig</Badge>;
}

function groupCategoryTone(category: GroupCategory): IconTileTone {
  if (category === "Musik") return "accent";
  if (category === "Ausschuss" || category === "Jugend") return "gold";
  if (category === "Seelsorge") return "success";
  return "primary";
}

export function DashboardClient({
  user,
  snapshot,
}: {
  user: CurrentUserContext;
  snapshot: DashboardSnapshot;
}) {
  const router = useRouter();
  const [isRefreshing, startTransition] = useTransition();
  const [busyId, setBusyId] = useState<string | null>(null);
  const [toast, setToast] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const isBusy = busyId !== null || isRefreshing;

  async function handleSignup(assignmentId: number) {
    if (isBusy) return;
    setBusyId(`slot-${assignmentId}`);
    setToast(null);
    setError(null);
    try {
      const res = await selfSignupWorshipAction(assignmentId);
      if (!res.ok) {
        setError(res.error);
        return;
      }
      setToast("Vielen Dank! Sie wurden für den Dienst eingetragen.");
      startTransition(() => {
        router.refresh();
      });
    } catch {
      setError("Dienst konnte nicht übernommen werden.");
    } finally {
      setBusyId(null);
    }
  }

  async function handleClaimKv(meetingId: number, task: "Protokollant" | "Andacht") {
    if (isBusy) return;
    setBusyId(`kv-${task}`);
    setToast(null);
    setError(null);
    try {
      const res = await claimCouncilTaskAction(meetingId, task);
      if (!res.ok) {
        setError(res.error);
        return;
      }
      setToast(
        task === "Protokollant"
          ? "Sie wurden als Protokollant eingetragen."
          : "Sie wurden für die Andacht eingetragen."
      );
      startTransition(() => {
        router.refresh();
      });
    } catch {
      setError("Aufgabe konnte nicht übernommen werden.");
    } finally {
      setBusyId(null);
    }
  }

  async function handleToggleTicketDone(ticketId: number, isDone: boolean) {
    if (isBusy) return;
    setBusyId(`ticket-${ticketId}`);
    setToast(null);
    setError(null);
    try {
      const res = await updateTicketAction(ticketId, {
        status: isDone ? "Open" : "Closed",
      });
      if (!res.ok) {
        setError(res.error);
        return;
      }
      setToast(isDone ? "Aufgabe wieder geöffnet." : "Aufgabe als erledigt markiert.");
      startTransition(() => {
        router.refresh();
      });
    } catch {
      setError("Aufgabenstatus konnte nicht aktualisiert werden.");
    } finally {
      setBusyId(null);
    }
  }

  const nextWs = snapshot.nextWorship;
  const pastor = nextWs?.assignments.find((a) => a.roleType === "Pfarrperson");
  const music = nextWs?.assignments.find((a) => a.roleType === "Musik");
  const combinedTickets = [
    ...snapshot.assignedTickets,
    ...snapshot.createdTickets.filter(
      (c) => !snapshot.assignedTickets.some((a) => a.id === c.id)
    ),
  ].slice(0, 5);

  const firstBuffet = snapshot.buffetPages[0];
  const openBuffetCount = firstBuffet
    ? firstBuffet.buffetItems.filter((b) => !b.claimedByUserId).length
    : 0;
  const totalBuffetCount = firstBuffet ? firstBuffet.buffetItems.length : 0;
  const filledRatio =
    totalBuffetCount > 0
      ? Math.round(((totalBuffetCount - openBuffetCount) / totalBuffetCount) * 100)
      : 0;

  const firstName = user.displayName.split(" ")[0] || user.displayName;
  const todayLabel = new Intl.DateTimeFormat("de-DE", {
    weekday: "long",
    day: "numeric",
    month: "long",
  }).format(new Date());

  return (
    <div className="space-y-7">
      <PageHeader
        overline="Marienkirchgemeinde Leipzig-Stötteritz"
        title={`Guten Tag, ${firstName}`}
        subtitle={`Heute ist ${todayLabel} · Ihr persönlicher Überblick über Gottesdienste, Dienste und Gemeindeleben.`}
        actions={
          <>
            <Link href="/mithelfen">
              <Button variant="outline" size="md">
                <HandHeart className="w-4 h-4 text-[var(--brand-accent)]" />
                <span>Mithelfen</span>
              </Button>
            </Link>
            <Link href="/tickets?neu=1">
              <Button size="md">
                <Plus className="w-4 h-4" />
                <span>Aufgabe / Idee</span>
              </Button>
            </Link>
          </>
        }
      />

      {toast && (
        <div className="px-4 py-3 rounded-[14px] bg-[var(--success-soft)] text-[var(--success)] text-sm font-medium border border-[var(--success)]/20">
          {toast}
        </div>
      )}
      {error && (
        <div className="px-4 py-3 rounded-[14px] bg-[var(--danger-soft)] text-[var(--danger)] text-sm font-medium border border-[var(--danger)]/20">
          {error}
        </div>
      )}

      {/* Pending Registrations Alert for Approvers */}
      {user.canApproveRegistrations && snapshot.pendingRegistrationsCount > 0 && (
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 px-5 py-3.5 rounded-[14px] bg-[var(--brand-gold-soft)] border border-[var(--brand-gold)]/30">
          <div className="flex items-center gap-3">
            <UserCheck className="w-5 h-5 text-[var(--brand-gold-text)] shrink-0" />
            <div className="text-sm">
              <strong className="font-semibold text-[var(--text-main)]">
                {snapshot.pendingRegistrationsCount} neue Registrierung
                {snapshot.pendingRegistrationsCount === 1 ? "" : "en"}
              </strong>{" "}
              <span className="text-[var(--text-muted)]">
                warten auf Prüfung und Freischaltung.
              </span>
            </div>
          </div>
          <Link href="/verwaltung">
            <Button size="sm">Registrierungen prüfen →</Button>
          </Link>
        </div>
      )}

      {/* Featured Hero Card: Next Worship Service with Stitch Warm Wash */}
      <Card variant="hero" padding="lg">
        {nextWs ? (
          <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-6">
            <div className="space-y-3 min-w-0 flex-1">
              <div className="flex flex-wrap items-center gap-2">
                <Badge variant="gold">
                  <Sparkles className="w-3 h-3" />
                  <span>Nächster Gottesdienst</span>
                </Badge>
                {nextWs.liturgicalDay && (
                  <Badge variant="accent">{nextWs.liturgicalDay}</Badge>
                )}
              </div>

              <h2 className="text-xl sm:text-[26px] sm:leading-tight font-bold tracking-[-0.015em] text-[var(--text-main)]">
                {nextWs.title}
              </h2>

              <div className="flex flex-wrap items-center gap-x-5 gap-y-1.5 text-sm text-[var(--text-muted)]">
                <span className="inline-flex items-center gap-1.5 font-medium text-[var(--text-main)]">
                  <Calendar className="w-4 h-4 text-[var(--brand-primary-text)]" />
                  {formatShortGermanDateTime(nextWs.startLocal)} Uhr
                </span>
                <span className="inline-flex items-center gap-1.5">
                  <MapPin className="w-4 h-4 text-[var(--brand-accent)]" />
                  {nextWs.location}
                </span>
              </div>

              <div className="flex flex-wrap gap-2 pt-0.5">
                {nextWs.hasCommunion && (
                  <Badge variant="primary">
                    <Wine className="w-3 h-3" /> Abendmahl
                  </Badge>
                )}
                {nextWs.hasBaptism && (
                  <Badge variant="primary">
                    <Droplets className="w-3 h-3" /> Taufe
                  </Badge>
                )}
                {nextWs.isFamilyService && (
                  <Badge variant="gold">
                    <Users className="w-3 h-3" /> Familiengottesdienst
                  </Badge>
                )}
                {nextWs.hasChurchCoffee && (
                  <Badge variant="accent">
                    <Coffee className="w-3 h-3" /> Kirchenkaffee
                  </Badge>
                )}
                {nextWs.specialFeatures && (
                  <Badge variant="neutral">{nextWs.specialFeatures}</Badge>
                )}
              </div>
            </div>

            <div className="lg:w-80 shrink-0 rounded-[14px] bg-[var(--bg-surface)]/85 border border-[var(--border-soft)] p-4 space-y-3">
              <div className="text-[11px] font-bold uppercase tracking-[0.07em] text-[var(--text-muted)]">
                Mitwirkende &amp; Dienste
              </div>
              <div className="space-y-2 text-xs">
                <div className="flex items-center justify-between gap-2">
                  <span className="text-[var(--text-muted)]">Liturgie</span>
                  <span className="font-semibold text-[var(--text-main)] truncate">
                    {pastor?.assignedUserDisplayName ?? "Noch offen"}
                  </span>
                </div>
                <div className="flex items-center justify-between gap-2">
                  <span className="text-[var(--text-muted)]">Musik</span>
                  <span className="font-semibold text-[var(--text-main)] truncate">
                    {music?.assignedGroupName ||
                      music?.assignedUserDisplayName ||
                      "Noch offen"}
                  </span>
                </div>
                {nextWs.offeringPurpose && (
                  <div className="flex items-center justify-between gap-2">
                    <span className="text-[var(--text-muted)]">Kollekte</span>
                    <span className="font-semibold text-[var(--text-main)] truncate max-w-[180px]">
                      {nextWs.offeringPurpose}
                    </span>
                  </div>
                )}
              </div>
              <Link href="/gottesdienste" className="block pt-1">
                <Button variant="primary" size="sm" className="w-full justify-between">
                  <span>Dienstplan &amp; Details öffnen</span>
                  <ArrowRight className="w-3.5 h-3.5" />
                </Button>
              </Link>
            </div>
          </div>
        ) : (
          <div className="py-4 text-sm text-[var(--text-muted)]">
            Aktuell ist kein kommender Gottesdienst eingetragen.
          </div>
        )}
      </Card>

      {/* Asymmetric 2-Column Editorial Grid (8 / 4) */}
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-6 items-start">
        {/* Left Main Column (8 cols) */}
        <div className="lg:col-span-8 space-y-6">
          {/* Open Worship Duties */}
          <Card>
            <div className="flex items-center justify-between gap-2 mb-4">
              <div className="flex items-center gap-2.5">
                <IconTile size="sm" tone={snapshot.openSlots.length > 0 ? "accent" : "success"}>
                  <HandHeart className="w-4 h-4" />
                </IconTile>
                <div>
                  <h2 className="text-base font-bold text-[var(--text-main)]">
                    Offene Dienste – Jetzt mithelfen
                  </h2>
                  <p className="text-xs text-[var(--text-muted)]">
                    Freiwillige Aufgaben rund um kommende Gottesdienste
                  </p>
                </div>
              </div>
              <Badge variant={snapshot.openSlots.length > 0 ? "accent" : "success"}>
                {snapshot.openSlots.length} offen
              </Badge>
            </div>

            {snapshot.openSlots.length === 0 ? (
              <div className="py-5 text-sm text-[var(--text-muted)] flex items-center gap-2">
                <HandHeart className="w-4 h-4 text-[var(--success)]" />
                <span>Alle kommenden Gottesdienst-Dienste sind besetzt. Vielen Dank!</span>
              </div>
            ) : (
              <div className="divide-y divide-[var(--border-soft)]">
                {snapshot.openSlots.slice(0, 4).map(({ service, assignment }) => (
                  <div
                    key={assignment.id}
                    className="py-3 first:pt-0 last:pb-0 flex flex-col sm:flex-row sm:items-center justify-between gap-3"
                  >
                    <div className="min-w-0">
                      <div className="flex items-center gap-2">
                        <span className="text-sm font-semibold text-[var(--text-main)] truncate">
                          {formatServiceRoleName(
                            assignment.roleType,
                            assignment.customRoleTitle
                          )}
                        </span>
                        {assignment.notes && (
                          <Badge variant="neutral">{assignment.notes}</Badge>
                        )}
                      </div>
                      <div className="text-xs text-[var(--text-muted)] truncate mt-0.5">
                        {formatShortGermanDateTime(service.startLocal)} Uhr · {service.title}
                      </div>
                    </div>
                    <Button
                      size="sm"
                      disabled={isBusy}
                      aria-busy={busyId === `slot-${assignment.id}`}
                      onClick={() => handleSignup(assignment.id)}
                      className="shrink-0"
                    >
                      {busyId === `slot-${assignment.id}` ? (
                        <>
                          <Loader2 className="w-3.5 h-3.5 animate-spin" aria-hidden="true" />
                          <span>Wird eingetragen…</span>
                        </>
                      ) : (
                        "Übernehmen"
                      )}
                    </Button>
                  </div>
                ))}
              </div>
            )}

            <div className="mt-4 pt-3 border-t border-[var(--border-soft)] flex justify-end">
              <Link
                href="/gottesdienste"
                className="text-xs font-semibold text-[var(--brand-primary-text)] hover:underline inline-flex items-center gap-1"
              >
                <span>Zur Gottesdienste-Übersicht</span>
                <ChevronRight className="w-3.5 h-3.5" />
              </Link>
            </div>
          </Card>

          {/* Meine Aufgaben & Tickets with interactive Stitch checkboxes */}
          <Card>
            <div className="flex items-center justify-between gap-2 mb-4">
              <div>
                <h2 className="text-base font-bold text-[var(--text-main)]">
                  Meine Aufgaben &amp; Tickets
                </h2>
                <p className="text-xs text-[var(--text-muted)]">
                  Direkt abhaken oder Details im Ticket öffnen
                </p>
              </div>
              <Link
                href="/tickets"
                className="text-xs font-semibold text-[var(--brand-primary-text)] hover:underline inline-flex items-center gap-1"
              >
                <span>Alle Aufgaben</span>
                <ChevronRight className="w-3.5 h-3.5" />
              </Link>
            </div>

            {combinedTickets.length === 0 ? (
              <p className="text-sm text-[var(--text-muted)] py-2">
                Aktuell sind keine offenen Aufgaben für Sie hinterlegt.
              </p>
            ) : (
              <div className="divide-y divide-[var(--border-soft)]">
                {combinedTickets.map((t) => {
                  const isDone = t.status === "Closed";
                  return (
                    <div
                      key={t.id}
                      className="py-3 first:pt-0 last:pb-0 flex items-start justify-between gap-3"
                    >
                      <div className="flex items-start gap-3 min-w-0">
                        <button
                          type="button"
                          disabled={isBusy}
                          onClick={() => handleToggleTicketDone(t.id, isDone)}
                          aria-label={
                            isDone
                              ? `${t.title} wieder öffnen`
                              : `${t.title} als erledigt markieren`
                          }
                          className={`mt-0.5 w-5 h-5 rounded-[6px] border flex items-center justify-center transition-colors cursor-pointer shrink-0 ${
                            isDone
                              ? "bg-[var(--brand-primary)] border-[var(--brand-primary)] text-white"
                              : "bg-[var(--bg-surface)] border-[var(--border-strong)] hover:border-[var(--brand-primary)]"
                          }`}
                        >
                          {busyId === `ticket-${t.id}` ? (
                            <Loader2 className="w-3 h-3 animate-spin" aria-hidden="true" />
                          ) : (
                            isDone && <Check className="w-3.5 h-3.5" />
                          )}
                        </button>
                        <Link href={`/tickets/${t.id}`} className="min-w-0 group">
                          <div
                            className={`text-sm font-semibold truncate transition-colors ${
                              isDone
                                ? "line-through text-[var(--text-muted)]"
                                : "text-[var(--text-main)] group-hover:text-[var(--brand-primary-text)]"
                            }`}
                          >
                            {t.title}
                          </div>
                          <div className="text-xs text-[var(--text-muted)] mt-0.5">
                            {t.dueDate
                              ? `Fällig: ${new Date(t.dueDate).toLocaleDateString("de-DE")}`
                              : t.affectedArea || t.type}
                          </div>
                        </Link>
                      </div>
                      <div className="shrink-0">{priorityBadge(t.priority)}</div>
                    </div>
                  );
                })}
              </div>
            )}
          </Card>

          {/* Exclusive Kirchenvorstand Quick Card (KV & Admin only) */}
          {user.canAccessKirchenvorstand && snapshot.nextCouncilMeeting && (
            <Card warm>
              <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 mb-4">
                <div>
                  <Badge variant="accent">Exklusiv für den Kirchenvorstand</Badge>
                  <h2 className="text-lg font-bold text-[var(--text-main)] mt-1.5 flex items-center gap-2">
                    <Landmark className="w-4 h-4 text-[var(--brand-primary-text)]" />
                    <span>{snapshot.nextCouncilMeeting.title}</span>
                  </h2>
                  <p className="text-xs text-[var(--text-muted)] mt-0.5">
                    {formatShortGermanDateTime(snapshot.nextCouncilMeeting.startLocal)} ·{" "}
                    {snapshot.nextCouncilMeeting.location}
                  </p>
                </div>
                <Link href={`/kirchenvorstand/${snapshot.nextCouncilMeeting.id}`}>
                  <Button variant="outline" size="sm">
                    Tagesordnung &amp; Protokoll →
                  </Button>
                </Link>
              </div>

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                <div className="flex items-center justify-between gap-3 p-3.5 rounded-xl bg-[var(--bg-surface)] border border-[var(--border-soft)]">
                  <div>
                    <div className="text-[11px] font-semibold uppercase tracking-wider text-[var(--text-muted)]">
                      Protokollant
                    </div>
                    <div className="text-sm font-semibold text-[var(--text-main)]">
                      {snapshot.nextCouncilMeeting.minuteTakerDisplayName ?? "Noch offen"}
                    </div>
                  </div>
                  {!snapshot.nextCouncilMeeting.minuteTakerUserId && (
                    <Button
                      size="sm"
                      disabled={isBusy}
                      aria-busy={busyId === "kv-Protokollant"}
                      onClick={() =>
                        handleClaimKv(snapshot.nextCouncilMeeting!.id, "Protokollant")
                      }
                    >
                      {busyId === "kv-Protokollant" ? (
                        <>
                          <Loader2 className="w-3.5 h-3.5 animate-spin" aria-hidden="true" />
                          <span>…</span>
                        </>
                      ) : (
                        "Übernehmen"
                      )}
                    </Button>
                  )}
                </div>

                <div className="flex items-center justify-between gap-3 p-3.5 rounded-xl bg-[var(--bg-surface)] border border-[var(--border-soft)]">
                  <div>
                    <div className="text-[11px] font-semibold uppercase tracking-wider text-[var(--text-muted)]">
                      Andacht
                    </div>
                    <div className="text-sm font-semibold text-[var(--text-main)]">
                      {snapshot.nextCouncilMeeting.devotionDisplayName ?? "Noch offen"}
                    </div>
                  </div>
                  {!snapshot.nextCouncilMeeting.devotionUserId && (
                    <Button
                      size="sm"
                      disabled={isBusy}
                      aria-busy={busyId === "kv-Andacht"}
                      onClick={() =>
                        handleClaimKv(snapshot.nextCouncilMeeting!.id, "Andacht")
                      }
                    >
                      {busyId === "kv-Andacht" ? (
                        <>
                          <Loader2 className="w-3.5 h-3.5 animate-spin" aria-hidden="true" />
                          <span>…</span>
                        </>
                      ) : (
                        "Übernehmen"
                      )}
                    </Button>
                  )}
                </div>
              </div>
            </Card>
          )}
        </div>

        {/* Right Editorial Sidebar (4 cols) */}
        <div className="lg:col-span-4 space-y-6">
          {/* Nächste Gemeindetermine */}
          <Card>
            <div className="flex items-center justify-between gap-2 mb-4">
              <h2 className="text-base font-bold text-[var(--text-main)]">
                Nächste Termine
              </h2>
              <a
                href="/api/kalender/export.ics"
                className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full text-xs font-semibold bg-[var(--bg-subtle)] border border-[var(--border-soft)] text-[var(--text-main)] hover:border-[var(--brand-primary)] transition-colors"
              >
                <Download className="w-3 h-3" />
                <span>.ics</span>
              </a>
            </div>

            {snapshot.upcomingOccurrences.length === 0 ? (
              <p className="text-sm text-[var(--text-muted)]">
                Keine Termine in den nächsten Wochen.
              </p>
            ) : (
              <div className="divide-y divide-[var(--border-soft)]">
                {snapshot.upcomingOccurrences.slice(0, 4).map((occ) => {
                  const p = formatLocalDateParts(occ.startLocal);
                  return (
                    <div
                      key={occ.sourceKey}
                      className="py-2.5 first:pt-0 last:pb-0 flex items-center gap-3"
                    >
                      <div className="w-11 h-11 rounded-xl bg-[var(--bg-subtle)] border border-[var(--border-soft)] flex flex-col items-center justify-center shrink-0">
                        <span className="text-[10px] font-bold text-[var(--brand-accent-text)] leading-none">
                          {p.monthShort}
                        </span>
                        <span className="text-sm font-bold text-[var(--text-main)] leading-tight">
                          {p.day}
                        </span>
                      </div>
                      <div className="min-w-0 flex-1">
                        <div className="text-sm font-semibold text-[var(--text-main)] truncate">
                          {occ.title}
                        </div>
                        <div className="text-xs text-[var(--text-muted)] truncate">
                          {p.time} Uhr · {occ.location ?? "Gemeindehaus"}
                        </div>
                      </div>
                    </div>
                  );
                })}
              </div>
            )}

            <div className="mt-4 pt-3 border-t border-[var(--border-soft)] flex justify-end">
              <Link
                href="/kalender"
                className="text-xs font-semibold text-[var(--brand-primary-text)] hover:underline inline-flex items-center gap-1"
              >
                <span>Alle Termine im Kalender</span>
                <ChevronRight className="w-3.5 h-3.5" />
              </Link>
            </div>
          </Card>

          {/* Meine Gruppen */}
          <Card>
            <div className="flex items-center justify-between gap-2 mb-3.5">
              <h2 className="text-base font-bold text-[var(--text-main)]">
                Meine Gruppen
              </h2>
              <Link
                href="/gruppen"
                className="text-xs font-semibold text-[var(--brand-primary-text)] hover:underline"
              >
                Alle Kreise
              </Link>
            </div>

            {snapshot.myGroups.length === 0 ? (
              <p className="text-sm text-[var(--text-muted)]">
                Sie sind noch keiner Gruppe beigetreten.{" "}
                <Link
                  href="/gruppen"
                  className="text-[var(--brand-primary-text)] font-semibold hover:underline"
                >
                  Gruppen entdecken
                </Link>
              </p>
            ) : (
              <div className="space-y-2.5">
                {snapshot.myGroups.slice(0, 3).map((g) => (
                  <Link
                    key={g.id}
                    href={`/gruppen/${g.id}`}
                    className="flex items-center justify-between gap-3 p-2.5 rounded-xl border border-[var(--border-soft)] hover:border-[var(--brand-primary)]/40 hover:bg-[var(--bg-subtle)]/70 transition-colors"
                  >
                    <div className="flex items-center gap-3 min-w-0">
                      <IconTile size="sm" tone={groupCategoryTone(g.category)}>
                        {g.category === "Musik" ? (
                          <Music className="w-4 h-4" />
                        ) : g.category === "Ausschuss" ? (
                          <Leaf className="w-4 h-4" />
                        ) : (
                          <Users className="w-4 h-4" />
                        )}
                      </IconTile>
                      <div className="min-w-0">
                        <div className="text-sm font-semibold text-[var(--text-main)] truncate">
                          {g.name}
                        </div>
                        <div className="text-xs text-[var(--text-muted)] truncate">
                          {g.memberships.filter((m) => m.status === "Active").length}{" "}
                          Mitglieder
                          {g.regularScheduleText ? ` · ${g.regularScheduleText}` : ""}
                        </div>
                      </div>
                    </div>
                    <ChevronRight className="w-4 h-4 text-[var(--text-muted)] shrink-0" />
                  </Link>
                ))}
              </div>
            )}
          </Card>

          {/* Aktive Mitbringlisten / Mithelfen */}
          <Card>
            <div className="flex items-center justify-between gap-2 mb-3.5">
              <h2 className="text-base font-bold text-[var(--text-main)]">
                Aktive Mitbringlisten
              </h2>
              <IconTile size="sm" tone="gold">
                <Utensils className="w-4 h-4" />
              </IconTile>
            </div>

            {firstBuffet ? (
              <div className="space-y-3">
                <div className="flex items-center justify-between gap-2 text-xs">
                  <span className="font-semibold text-[var(--text-main)] truncate">
                    {firstBuffet.title}
                  </span>
                  <Badge variant={openBuffetCount > 0 ? "accent" : "success"}>
                    {openBuffetCount} von {totalBuffetCount} offen
                  </Badge>
                </div>
                <div className="h-2 rounded-full bg-[var(--bg-subtle)] overflow-hidden">
                  <div
                    className="h-full rounded-full bg-[var(--brand-primary)] transition-all"
                    style={{ width: `${filledRatio}%` }}
                  />
                </div>
                <div className="flex items-center justify-between text-xs pt-1">
                  <span className="text-[var(--text-muted)] truncate">
                    {snapshot.buffetPages.length} aktive Liste
                    {snapshot.buffetPages.length === 1 ? "" : "n"}
                  </span>
                  <Link
                    href="/mithelfen"
                    className="font-semibold text-[var(--brand-primary-text)] hover:underline shrink-0"
                  >
                    Jetzt eintragen →
                  </Link>
                </div>
              </div>
            ) : (
              <p className="text-sm text-[var(--text-muted)]">
                Aktuell keine offenen Mithelfen-Listen.
              </p>
            )}
          </Card>
        </div>
      </div>
    </div>
  );
}
