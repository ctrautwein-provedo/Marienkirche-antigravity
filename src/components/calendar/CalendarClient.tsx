"use client";

import {
  ArrowRight,
  Calendar as CalendarIcon,
  ChevronLeft,
  ChevronRight,
  Download,
  HandHeart,
  List,
  MapPin,
  Plus,
  Repeat,
  Trash2,
} from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useMemo, useState } from "react";
import {
  cancelOccurrenceAction,
  deleteCalendarEventAction,
  saveCalendarEventAction,
  setEventRsvpAction,
} from "@/app/actions/portal";
import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Card } from "@/components/ui/Card";
import { FilterBar, SegmentedControl } from "@/components/ui/FilterBar";
import { FieldLabel, Input, Select, Textarea } from "@/components/ui/FormControls";
import { IconTile } from "@/components/ui/IconTile";
import { Modal } from "@/components/ui/Modal";
import { PageHeader } from "@/components/ui/PageHeader";
import {
  daysInMonth,
  formatDateOnly,
  formatServiceRoleName,
  getDayOfWeek,
} from "@/lib/calendar/recurrence";
import { formatLocalDateParts, formatShortGermanDateTime } from "@/lib/format";
import {
  CalendarEvent,
  CalendarOccurrence,
  CurrentUserContext,
  EventCategory,
  ParishGroupWithMembers,
  RecurrencePattern,
  RsvpStatus,
  WorshipService,
} from "@/lib/types";

const MONTH_NAMES = [
  "Januar",
  "Februar",
  "März",
  "April",
  "Mai",
  "Juni",
  "Juli",
  "August",
  "September",
  "Oktober",
  "November",
  "Dezember",
];

export function CalendarClient({
  user,
  occurrences,
  events,
  groups,
  worshipServices = [],
}: {
  user: CurrentUserContext;
  occurrences: CalendarOccurrence[];
  events: CalendarEvent[];
  groups: ParishGroupWithMembers[];
  worshipServices?: WorshipService[];
}) {
  const router = useRouter();
  const [view, setView] = useState<"agenda" | "month">("agenda");
  const [categoryFilter, setCategoryFilter] = useState<string>("all");
  const [onlyMyGroups, setOnlyMyGroups] = useState(false);

  const now = new Date();
  const todayStr = now.toISOString().slice(0, 10);
  const [monthYear, setMonthYear] = useState<{ year: number; month: number }>({
    year: 2026,
    month: 12,
  });

  // Event Editor Modal
  const [modalOpen, setModalOpen] = useState(false);
  const [title, setTitle] = useState("");
  const [description, setDescription] = useState("");
  const [location, setLocation] = useState("Pfarrhaus, Dorstigstraße 5");
  const [datePart, setDatePart] = useState(todayStr);
  const [startTime, setStartTime] = useState("18:00");
  const [endTime, setEndTime] = useState("19:30");
  const [category, setCategory] = useState<EventCategory>("Gemeinde");
  const [groupId, setGroupId] = useState<string>("");
  const [isPublic, setIsPublic] = useState(true);
  const [recurrence, setRecurrence] = useState<RecurrencePattern>("None");
  const [recurrenceUntil, setRecurrenceUntil] = useState("2027-06-30");
  const [feedback, setFeedback] = useState<string | null>(null);

  const myGroupIds = useMemo(
    () =>
      new Set(
        groups
          .filter((g) =>
            g.memberships.some((m) => m.userId === user.userId && m.status === "Active")
          )
          .map((g) => g.id)
      ),
    [groups, user.userId]
  );

  const leaderGroupIds = useMemo(
    () =>
      new Set(
        groups
          .filter((g) =>
            g.memberships.some(
              (m) =>
                m.userId === user.userId && m.status === "Active" && m.role === "Leader"
            )
          )
          .map((g) => g.id)
      ),
    [groups, user.userId]
  );

  const canCreate = user.isAdmin || leaderGroupIds.size > 0;

  const filtered = useMemo(() => {
    return occurrences.filter((o) => {
      if (onlyMyGroups && (!o.groupId || !myGroupIds.has(o.groupId))) return false;
      if (categoryFilter !== "all" && o.categoryLabel !== categoryFilter) return false;
      return true;
    });
  }, [occurrences, onlyMyGroups, categoryFilter, myGroupIds]);

  const upcomingParishQuickList = useMemo(
    () =>
      occurrences
        .filter((o) => o.occurrenceDate >= todayStr)
        .slice(0, 5),
    [occurrences, todayStr]
  );

  const openWorshipSlots = useMemo(
    () =>
      worshipServices
        .filter((s) => s.startLocal.slice(0, 10) >= todayStr)
        .sort((a, b) => a.startLocal.localeCompare(b.startLocal))
        .flatMap((service) =>
          service.assignments
            .filter(
              (a) => a.allowSelfSignup && !a.assignedUserId && !a.assignedGroupId
            )
            .map((assignment) => ({ service, assignment }))
        ),
    [worshipServices, todayStr]
  );

  const rsvpLookup = useMemo(() => {
    const map = new Map<string, RsvpStatus>();
    for (const ev of events) {
      for (const r of ev.rsvps ?? []) {
        if (r.userId === user.userId) {
          map.set(`${ev.id}-${r.occurrenceDate}`, r.status);
        }
      }
    }
    return map;
  }, [events, user.userId]);

  async function handleRsvp(eventId: number, date: string, status: RsvpStatus) {
    await setEventRsvpAction(eventId, date, status);
    router.refresh();
  }

  async function handleCreateEvent(e: React.FormEvent) {
    e.preventDefault();
    const res = await saveCalendarEventAction({
      title,
      description,
      location,
      startLocal: `${datePart}T${startTime}:00`,
      endLocal: `${datePart}T${endTime}:00`,
      allDay: false,
      category,
      groupId: groupId ? Number(groupId) : null,
      isPublicToParish: isPublic,
      recurrencePattern: recurrence,
      recurrenceUntil: recurrence !== "None" ? recurrenceUntil : null,
    });
    if (!res.ok) {
      setFeedback(res.error);
      return;
    }
    setModalOpen(false);
    setFeedback("Termin gespeichert.");
    router.refresh();
  }

  const monthDays = useMemo(() => {
    const dim = daysInMonth(monthYear.year, monthYear.month);
    const firstDow = (getDayOfWeek(monthYear.year, monthYear.month, 1) + 6) % 7;
    const cells: Array<{ dateStr: string | null; dayNum: number | null }> = [];
    for (let i = 0; i < firstDow; i++) cells.push({ dateStr: null, dayNum: null });
    for (let d = 1; d <= dim; d++) {
      cells.push({
        dateStr: formatDateOnly(monthYear.year, monthYear.month, d),
        dayNum: d,
      });
    }
    return cells;
  }, [monthYear]);

  function shiftMonth(delta: number) {
    setMonthYear((prev) => {
      let m = prev.month + delta;
      let y = prev.year;
      if (m < 1) {
        m = 12;
        y -= 1;
      } else if (m > 12) {
        m = 1;
        y += 1;
      }
      return { year: y, month: m };
    });
  }

  return (
    <div className="space-y-6">
      <PageHeader
        overline="Termine"
        title="Gemeindekalender"
        subtitle="Gottesdienste, Proben, Gruppenabende und Konzerte mit Zu-/Absage & .ics-Export."
        actions={
          <>
            <a href="/api/kalender/export.ics">
              <Button variant="outline" size="md">
                <Download className="w-4 h-4" />
                <span>.ics Export</span>
              </Button>
            </a>
            {canCreate && (
              <Button size="md" onClick={() => setModalOpen(true)}>
                <Plus className="w-4 h-4" />
                <span>Neuer Termin</span>
              </Button>
            )}
          </>
        }
      />

      {feedback && (
        <div className="px-4 py-3 rounded-[14px] bg-[var(--success-soft)] text-[var(--success)] text-sm font-medium">
          {feedback}
        </div>
      )}

      {/* Framed Stitch Toolbar */}
      <FilterBar>
        <div className="flex flex-wrap items-center gap-1.5">
          {["all", "Gottesdienst", "Gemeinde", "Gruppe", "Konzert", "Sitzung"].map(
            (cat) => (
              <button
                key={cat}
                type="button"
                onClick={() => setCategoryFilter(cat)}
                className={`px-3 py-1.5 rounded-full text-xs font-semibold border transition-colors cursor-pointer ${
                  categoryFilter === cat
                    ? "bg-[var(--brand-primary)] text-white border-transparent"
                    : "bg-[var(--bg-subtle)] text-[var(--text-muted)] border-[var(--border-soft)] hover:text-[var(--text-main)]"
                }`}
              >
                {cat === "all" ? "Alle Kategorien" : cat}
              </button>
            )
          )}

          <label className="inline-flex items-center gap-2 px-3 py-1.5 rounded-full text-xs font-semibold border border-[var(--border-soft)] bg-[var(--bg-subtle)] cursor-pointer text-[var(--text-main)]">
            <input
              type="checkbox"
              checked={onlyMyGroups}
              onChange={(e) => setOnlyMyGroups(e.target.checked)}
              className="accent-[var(--brand-primary)]"
            />
            <span>Nur meine Gruppen</span>
          </label>
        </div>

        <SegmentedControl
          value={view}
          onChange={setView}
          options={[
            {
              value: "agenda",
              label: "Liste",
              icon: <List className="w-3.5 h-3.5" />,
            },
            {
              value: "month",
              label: "Monat",
              icon: <CalendarIcon className="w-3.5 h-3.5" />,
            },
          ]}
        />
      </FilterBar>

      {/* 2-Column Editorial Grid (8 / 4) */}
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-6 items-start">
        {/* Left Main Content (8 cols) */}
        <div className="lg:col-span-8">
          {view === "month" ? (
            <Card padding="md">
              <div className="flex items-center justify-between mb-4">
                <h2 className="text-lg font-bold">
                  {MONTH_NAMES[monthYear.month - 1]} {monthYear.year}
                </h2>
                <div className="flex items-center gap-1">
                  <Button variant="outline" size="sm" onClick={() => shiftMonth(-1)}>
                    <ChevronLeft className="w-4 h-4" />
                  </Button>
                  <Button variant="outline" size="sm" onClick={() => shiftMonth(1)}>
                    <ChevronRight className="w-4 h-4" />
                  </Button>
                </div>
              </div>

              <div className="grid grid-cols-7 gap-1.5 text-center text-[11px] font-bold uppercase tracking-wider text-[var(--text-muted)] pb-2">
                {["Mo", "Di", "Mi", "Do", "Fr", "Sa", "So"].map((d) => (
                  <div key={d}>{d}</div>
                ))}
              </div>

              <div className="grid grid-cols-7 gap-1.5">
                {monthDays.map((cell, idx) => {
                  const dayItems = cell.dateStr
                    ? filtered.filter((o) => o.occurrenceDate === cell.dateStr)
                    : [];
                  return (
                    <div
                      key={idx}
                      className={`min-h-[88px] rounded-xl p-1.5 border text-left ${
                        cell.dateStr
                          ? "bg-[var(--bg-canvas)] border-[var(--border-soft)]"
                          : "border-transparent"
                      }`}
                    >
                      {cell.dayNum && (
                        <div className="text-xs font-bold text-[var(--text-muted)] mb-1">
                          {cell.dayNum}
                        </div>
                      )}
                      <div className="space-y-1">
                        {dayItems.slice(0, 3).map((item) => (
                          <div
                            key={item.sourceKey}
                            title={`${item.startLocal.slice(11, 16)} ${item.title}`}
                            className={`px-1.5 py-0.5 rounded text-[10px] font-semibold truncate ${
                              item.isWorshipService
                                ? "bg-[var(--brand-accent-soft)] text-[var(--brand-accent-text)]"
                                : "bg-[var(--brand-primary-soft)] text-[var(--brand-primary-text)]"
                            }`}
                          >
                            {item.startLocal.slice(11, 16)} {item.title}
                          </div>
                        ))}
                        {dayItems.length > 3 && (
                          <div className="text-[10px] text-[var(--text-muted)] px-1">
                            +{dayItems.length - 3} weitere
                          </div>
                        )}
                      </div>
                    </div>
                  );
                })}
              </div>
            </Card>
          ) : (
            <div className="space-y-3">
              {filtered.slice(0, 40).map((occ) => {
                const p = formatLocalDateParts(occ.startLocal);
                const rsvp = occ.calendarEventId
                  ? rsvpLookup.get(`${occ.calendarEventId}-${occ.occurrenceDate}`)
                  : undefined;
                const canManage =
                  occ.calendarEventId != null &&
                  (user.isAdmin ||
                    (occ.groupId != null && leaderGroupIds.has(occ.groupId)));

                return (
                  <Card key={occ.sourceKey} padding="sm" interactive>
                    <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
                      <div className="flex items-start gap-3.5 min-w-0">
                        <div className="w-12 h-12 rounded-xl bg-[var(--bg-subtle)] border border-[var(--border-soft)] flex flex-col items-center justify-center shrink-0">
                          <span className="text-[10px] font-bold text-[var(--brand-accent-text)] leading-none">
                            {p.monthShort}
                          </span>
                          <span className="text-base font-bold text-[var(--text-main)] leading-tight">
                            {p.day}
                          </span>
                        </div>
                        <div className="min-w-0">
                          <div className="flex flex-wrap items-center gap-1.5">
                            <span className="text-sm font-bold text-[var(--text-main)]">
                              {occ.title}
                            </span>
                            <Badge variant={occ.isWorshipService ? "accent" : "primary"}>
                              {occ.categoryLabel}
                            </Badge>
                            {occ.isRecurring && (
                              <Badge variant="neutral">
                                <Repeat className="w-3 h-3" /> Serie
                              </Badge>
                            )}
                          </div>
                          <div className="text-xs text-[var(--text-muted)] mt-1 flex flex-wrap gap-x-3 gap-y-1">
                            <span>
                              {p.weekdayShort}, {p.dateStr} · {p.time}–
                              {occ.endLocal.slice(11, 16)} Uhr
                            </span>
                            {occ.location && (
                              <span className="inline-flex items-center gap-1">
                                <MapPin className="w-3 h-3" />
                                {occ.location}
                              </span>
                            )}
                          </div>
                          {occ.description && (
                            <p className="text-xs text-[var(--text-muted)] mt-1 line-clamp-2">
                              {occ.description}
                            </p>
                          )}
                        </div>
                      </div>

                      {/* Actions: RSVP or Manage */}
                      <div className="flex flex-wrap items-center gap-1.5 shrink-0">
                        {occ.calendarEventId && (
                          <>
                            {(
                              [
                                { key: "Attending", label: "Zusage" },
                                { key: "Maybe", label: "Vielleicht" },
                                { key: "Declined", label: "Absage" },
                              ] as const
                            ).map((opt) => (
                              <button
                                key={opt.key}
                                type="button"
                                onClick={() =>
                                  handleRsvp(
                                    occ.calendarEventId!,
                                    occ.occurrenceDate,
                                    opt.key
                                  )
                                }
                                className={`px-2.5 py-1 rounded-[8px] text-xs font-semibold border cursor-pointer transition-colors ${
                                  rsvp === opt.key
                                    ? "bg-[var(--brand-primary)] text-white border-transparent"
                                    : "bg-[var(--bg-surface)] text-[var(--text-muted)] border-[var(--border-soft)] hover:text-[var(--text-main)]"
                                }`}
                              >
                                {opt.label}
                              </button>
                            ))}
                          </>
                        )}

                        {canManage && occ.isRecurring && (
                          <Button
                            variant="ghost"
                            size="sm"
                            title="Dieses Einzeldatum absagen"
                            onClick={async () => {
                              await cancelOccurrenceAction(
                                occ.calendarEventId!,
                                occ.occurrenceDate
                              );
                              router.refresh();
                            }}
                          >
                            Termin aussetzen
                          </Button>
                        )}

                        {canManage && (
                          <Button
                            variant="ghost"
                            size="sm"
                            title="Terminreihe löschen"
                            onClick={async () => {
                              await deleteCalendarEventAction(occ.calendarEventId!);
                              router.refresh();
                            }}
                          >
                            <Trash2 className="w-3.5 h-3.5 text-[var(--danger)]" />
                          </Button>
                        )}
                      </div>
                    </div>
                  </Card>
                );
              })}
            </div>
          )}
        </div>

        {/* Right Editorial Sidebar (4 cols) */}
        <div className="lg:col-span-4 space-y-6">
          {/* Compact Mini Month Navigator */}
          <Card padding="sm">
            <div className="flex items-center justify-between mb-3">
              <div className="text-sm font-bold text-[var(--text-main)]">
                {MONTH_NAMES[monthYear.month - 1]} {monthYear.year}
              </div>
              <div className="flex items-center gap-1">
                <Button
                  variant="ghost"
                  size="sm"
                  aria-label="Vorheriger Monat"
                  onClick={() => shiftMonth(-1)}
                >
                  <ChevronLeft className="w-4 h-4" />
                </Button>
                <Button
                  variant="ghost"
                  size="sm"
                  aria-label="Nächster Monat"
                  onClick={() => shiftMonth(1)}
                >
                  <ChevronRight className="w-4 h-4" />
                </Button>
              </div>
            </div>
            <div className="grid grid-cols-7 gap-1 text-center text-[10px] font-bold text-[var(--text-muted)] mb-1">
              {["Mo", "Di", "Mi", "Do", "Fr", "Sa", "So"].map((d) => (
                <div key={d}>{d}</div>
              ))}
            </div>
            <div className="grid grid-cols-7 gap-1 text-center text-xs">
              {monthDays.map((cell, idx) => {
                const count = cell.dateStr
                  ? filtered.filter((o) => o.occurrenceDate === cell.dateStr).length
                  : 0;
                const isToday = cell.dateStr === todayStr;
                return (
                  <button
                    key={idx}
                    type="button"
                    disabled={!cell.dayNum}
                    onClick={() => cell.dayNum && setView("month")}
                    className={`h-7 rounded-lg flex flex-col items-center justify-center relative transition-colors ${
                      !cell.dayNum
                        ? "opacity-0 cursor-default"
                        : isToday
                        ? "bg-[var(--brand-primary)] text-white font-bold cursor-pointer"
                        : count > 0
                        ? "bg-[var(--bg-subtle)] text-[var(--text-main)] font-semibold hover:bg-[var(--brand-primary-soft)] cursor-pointer"
                        : "text-[var(--text-muted)] hover:bg-[var(--bg-subtle)] cursor-pointer"
                    }`}
                  >
                    <span>{cell.dayNum}</span>
                    {count > 0 && !isToday && (
                      <span className="w-1 h-1 rounded-full bg-[var(--brand-accent)] absolute bottom-0.5" />
                    )}
                  </button>
                );
              })}
            </div>
          </Card>

          {/* Nächste Gemeindetermine */}
          <Card>
            <div className="flex items-center justify-between gap-2 mb-3.5">
              <h2 className="text-base font-bold text-[var(--text-main)]">
                Nächste Gemeindetermine
              </h2>
              <Badge variant="primary">{upcomingParishQuickList.length}</Badge>
            </div>
            {upcomingParishQuickList.length === 0 ? (
              <p className="text-xs text-[var(--text-muted)]">
                Keine anstehenden Termine gefunden.
              </p>
            ) : (
              <div className="divide-y divide-[var(--border-soft)]">
                {upcomingParishQuickList.map((occ) => {
                  const p = formatLocalDateParts(occ.startLocal);
                  return (
                    <div
                      key={occ.sourceKey}
                      className="py-2.5 first:pt-0 last:pb-0 flex items-center gap-2.5"
                    >
                      <div className="w-9 h-9 rounded-lg bg-[var(--bg-subtle)] border border-[var(--border-soft)] flex flex-col items-center justify-center shrink-0">
                        <span className="text-[9px] font-bold text-[var(--brand-accent-text)] leading-none">
                          {p.monthShort}
                        </span>
                        <span className="text-xs font-bold text-[var(--text-main)] leading-tight">
                          {p.day}
                        </span>
                      </div>
                      <div className="min-w-0">
                        <div className="text-xs font-semibold text-[var(--text-main)] truncate">
                          {occ.title}
                        </div>
                        <div className="text-[11px] text-[var(--text-muted)] truncate">
                          {p.time} Uhr · {occ.categoryLabel}
                        </div>
                      </div>
                    </div>
                  );
                })}
              </div>
            )}
          </Card>

          {/* Offene Dienste Quick Card */}
          <Card>
            <div className="flex items-center justify-between gap-2 mb-3.5">
              <div className="flex items-center gap-2">
                <IconTile size="sm" tone={openWorshipSlots.length > 0 ? "accent" : "success"}>
                  <HandHeart className="w-4 h-4" />
                </IconTile>
                <h2 className="text-base font-bold text-[var(--text-main)]">
                  Offene Dienste
                </h2>
              </div>
              <Badge variant={openWorshipSlots.length > 0 ? "accent" : "success"}>
                {openWorshipSlots.length}
              </Badge>
            </div>

            {openWorshipSlots.length === 0 ? (
              <p className="text-xs text-[var(--text-muted)]">
                Alle kommenden Gottesdienst-Dienste sind besetzt.
              </p>
            ) : (
              <div className="space-y-2.5">
                {openWorshipSlots.slice(0, 3).map(({ service, assignment }) => (
                  <div
                    key={assignment.id}
                    className="p-2.5 rounded-xl bg-[var(--bg-subtle)]/70 border border-[var(--border-soft)]"
                  >
                    <div className="text-xs font-bold text-[var(--text-main)]">
                      {formatServiceRoleName(
                        assignment.roleType,
                        assignment.customRoleTitle
                      )}
                    </div>
                    <div className="text-[11px] text-[var(--text-muted)] truncate mt-0.5">
                      {formatShortGermanDateTime(service.startLocal)} Uhr · {service.title}
                    </div>
                  </div>
                ))}
              </div>
            )}

            <Link href="/gottesdienste" className="block mt-3.5">
              <Button variant="outline" size="sm" className="w-full justify-between">
                <span>Dienste im Liturgischen Plan</span>
                <ArrowRight className="w-3.5 h-3.5" />
              </Button>
            </Link>
          </Card>
        </div>
      </div>

      {/* Create Event Modal */}
      <Modal
        open={modalOpen}
        onClose={() => setModalOpen(false)}
        title="Neuen Termin eintragen"
      >
        <form onSubmit={handleCreateEvent} className="space-y-3.5">
          <div>
            <FieldLabel>Titel *</FieldLabel>
            <Input
              type="text"
              required
              value={title}
              onChange={(e) => setTitle(e.target.value)}
            />
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-3 gap-2">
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
              <FieldLabel>Von</FieldLabel>
              <Input
                type="time"
                required
                value={startTime}
                onChange={(e) => setStartTime(e.target.value)}
              />
            </div>
            <div>
              <FieldLabel>Bis</FieldLabel>
              <Input
                type="time"
                required
                value={endTime}
                onChange={(e) => setEndTime(e.target.value)}
              />
            </div>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <div>
              <FieldLabel>Kategorie</FieldLabel>
              <Select
                value={category}
                onChange={(e) => setCategory(e.target.value as EventCategory)}
              >
                <option value="Gemeinde">Gemeinde</option>
                <option value="Gruppe">Gruppe</option>
                <option value="Konzert">Konzert</option>
                <option value="Sitzung">Sitzung</option>
                <option value="Freizeit">Freizeit</option>
              </Select>
            </div>
            <div>
              <FieldLabel>Gruppe (optional)</FieldLabel>
              <Select
                value={groupId}
                onChange={(e) => setGroupId(e.target.value)}
              >
                <option value="">– Allgemeine Gemeinde –</option>
                {groups
                  .filter((g) => user.isAdmin || leaderGroupIds.has(g.id))
                  .map((g) => (
                    <option key={g.id} value={g.id}>
                      {g.name}
                    </option>
                  ))}
              </Select>
            </div>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <div>
              <FieldLabel>Wiederholung</FieldLabel>
              <Select
                value={recurrence}
                onChange={(e) => setRecurrence(e.target.value as RecurrencePattern)}
              >
                <option value="None">Einmalig</option>
                <option value="Weekly">Wöchentlich</option>
                <option value="BiWeekly">14-täglich</option>
                <option value="MonthlyDate">Monatlich (gleiches Datum)</option>
                <option value="MonthlyNthWeekday">Monatlich (z. B. 2. Samstag)</option>
              </Select>
            </div>
            {recurrence !== "None" && (
              <div>
                <FieldLabel>Serie bis</FieldLabel>
                <Input
                  type="date"
                  value={recurrenceUntil}
                  onChange={(e) => setRecurrenceUntil(e.target.value)}
                />
              </div>
            )}
          </div>

          <div>
            <FieldLabel>Ort</FieldLabel>
            <Input
              type="text"
              value={location}
              onChange={(e) => setLocation(e.target.value)}
            />
          </div>

          <div>
            <FieldLabel>Beschreibung</FieldLabel>
            <Textarea
              rows={2}
              value={description}
              onChange={(e) => setDescription(e.target.value)}
            />
          </div>

          <label className="inline-flex items-center gap-2 text-xs font-semibold cursor-pointer">
            <input
              type="checkbox"
              checked={isPublic}
              onChange={(e) => setIsPublic(e.target.checked)}
              className="accent-[var(--brand-primary)]"
            />
            <span>Für alle Gemeindemitglieder im Kalender sichtbar</span>
          </label>

          <div className="flex justify-end gap-2 pt-2 border-t border-[var(--border-soft)]">
            <Button type="button" variant="outline" onClick={() => setModalOpen(false)}>
              Abbrechen
            </Button>
            <Button type="submit">Speichern</Button>
          </div>
        </form>
      </Modal>
    </div>
  );
}
