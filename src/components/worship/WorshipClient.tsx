"use client";

import {
  Calendar,
  CheckCircle2,
  Coffee,
  Droplets,
  Edit3,
  HandHeart,
  List,
  MapPin,
  Plus,
  Trash2,
  Users,
  Wine,
} from "lucide-react";
import { useRouter } from "next/navigation";
import { useMemo, useState } from "react";
import {
  deleteWorshipServiceAction,
  releaseWorshipAction,
  saveWorshipServiceAction,
  selfSignupWorshipAction,
} from "@/app/actions/portal";
import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Card } from "@/components/ui/Card";
import { FilterBar, SegmentedControl } from "@/components/ui/FilterBar";
import { FieldLabel, Input } from "@/components/ui/FormControls";
import { Modal } from "@/components/ui/Modal";
import { PageHeader } from "@/components/ui/PageHeader";
import { WorshipMonthCalendar } from "@/components/worship/WorshipMonthCalendar";
import { formatServiceRoleName } from "@/lib/calendar/recurrence";
import { WorshipAssignmentInput } from "@/lib/data/types";
import { formatFullGermanDateTime, formatLocalDateParts } from "@/lib/format";
import {
  CurrentUserContext,
  ParishGroupWithMembers,
  ServiceRoleType,
  UserProfile,
  WorshipService,
} from "@/lib/types";

const ROLE_TYPES: ServiceRoleType[] = [
  "Pfarrperson",
  "Kirchner",
  "Lektor",
  "Musik",
  "Technik",
  "Kirchenkaffee",
  "Kindergottesdienst",
  "Sonstiges",
];

export function WorshipClient({
  user,
  services,
  users,
  groups,
}: {
  user: CurrentUserContext;
  services: WorshipService[];
  users: UserProfile[];
  groups: ParishGroupWithMembers[];
}) {
  const router = useRouter();
  const [viewMode, setViewMode] = useState<"month" | "list">("month");
  const [filterMode, setFilterMode] = useState<"upcoming" | "all">("upcoming");
  const [selectedServiceId, setSelectedServiceId] = useState<number | null>(null);
  const [openSlotsModalOpen, setOpenSlotsModalOpen] = useState(false);
  const [openSlotsRoleFilter, setOpenSlotsRoleFilter] = useState<string>("all");
  const [busyId, setBusyId] = useState<number | null>(null);
  const [feedback, setFeedback] = useState<{ type: "ok" | "err"; text: string } | null>(
    null
  );

  // Create/Edit Modal State
  const [modalOpen, setModalOpen] = useState(false);
  const [editingId, setEditingId] = useState<number | undefined>(undefined);
  const [title, setTitle] = useState("");
  const [liturgicalDay, setLiturgicalDay] = useState("");
  const [datePart, setDatePart] = useState("2026-12-20");
  const [startTime, setStartTime] = useState("10:00");
  const [endTime, setEndTime] = useState("11:00");
  const [location, setLocation] = useState("Marienkirche Leipzig-Stötteritz (Lochmannstr. 1)");
  const [hasCommunion, setHasCommunion] = useState(false);
  const [hasBaptism, setHasBaptism] = useState(false);
  const [isFamilyService, setIsFamilyService] = useState(false);
  const [hasChurchCoffee, setHasChurchCoffee] = useState(false);
  const [specialFeatures, setSpecialFeatures] = useState("");
  const [offeringPurpose, setOfferingPurpose] = useState("");
  const [assignments, setAssignments] = useState<WorshipAssignmentInput[]>([]);

  const today = new Date().toISOString().slice(0, 10);
  const visibleServices =
    filterMode === "upcoming"
      ? services.filter((s) => s.startLocal.slice(0, 10) >= today)
      : services;
  const shown = visibleServices.length > 0 ? visibleServices : services;
  const selectedService =
    selectedServiceId !== null
      ? services.find((s) => s.id === selectedServiceId) ?? null
      : null;

  const openSlotsList = useMemo(() => {
    return [...shown]
      .sort((a, b) => a.startLocal.localeCompare(b.startLocal))
      .flatMap((service) =>
        service.assignments
          .filter(
            (a) => a.allowSelfSignup && !a.assignedUserId && !a.assignedGroupId
          )
          .map((assignment) => ({
            service,
            assignment,
            roleName: formatServiceRoleName(
              assignment.roleType,
              assignment.customRoleTitle
            ),
          }))
      );
  }, [shown]);

  const openSlotsCount = openSlotsList.length;

  const uniqueOpenRoles = useMemo(
    () => Array.from(new Set(openSlotsList.map((item) => item.roleName))),
    [openSlotsList]
  );

  const filteredOpenSlots = useMemo(
    () =>
      openSlotsRoleFilter === "all"
        ? openSlotsList
        : openSlotsList.filter((item) => item.roleName === openSlotsRoleFilter),
    [openSlotsList, openSlotsRoleFilter]
  );

  const groupedOpenSlots = useMemo(() => {
    const groupsMap = new Map<
      string,
      {
        dateStr: string;
        dateLabel: string;
        items: typeof filteredOpenSlots;
      }
    >();
    for (const item of filteredOpenSlots) {
      const dateStr = item.service.startLocal.slice(0, 10);
      let grp = groupsMap.get(dateStr);
      if (!grp) {
        const parts = formatLocalDateParts(item.service.startLocal);
        grp = {
          dateStr,
          dateLabel: `${parts.weekdayLong}, ${parts.dateStr}`,
          items: [],
        };
        groupsMap.set(dateStr, grp);
      }
      grp.items.push(item);
    }
    return Array.from(groupsMap.values());
  }, [filteredOpenSlots]);

  function openCreateModal() {
    setEditingId(undefined);
    setTitle("Gottesdienst");
    setLiturgicalDay("");
    setDatePart(today);
    setStartTime("10:00");
    setEndTime("11:00");
    setLocation("Marienkirche Leipzig-Stötteritz (Lochmannstr. 1)");
    setHasCommunion(false);
    setHasBaptism(false);
    setIsFamilyService(false);
    setHasChurchCoffee(false);
    setSpecialFeatures("");
    setOfferingPurpose("");
    setAssignments([
      { roleType: "Pfarrperson", allowSelfSignup: false },
      { roleType: "Musik", allowSelfSignup: false },
      { roleType: "Kirchner", allowSelfSignup: true },
      { roleType: "Lektor", allowSelfSignup: true },
      { roleType: "Kirchenkaffee", allowSelfSignup: true },
    ]);
    setModalOpen(true);
  }

  function openEditModal(ws: WorshipService) {
    setEditingId(ws.id);
    setTitle(ws.title);
    setLiturgicalDay(ws.liturgicalDay ?? "");
    setDatePart(ws.startLocal.slice(0, 10));
    setStartTime(ws.startLocal.slice(11, 16));
    setEndTime(ws.endLocal.slice(11, 16));
    setLocation(ws.location);
    setHasCommunion(ws.hasCommunion);
    setHasBaptism(ws.hasBaptism);
    setIsFamilyService(ws.isFamilyService);
    setHasChurchCoffee(ws.hasChurchCoffee);
    setSpecialFeatures(ws.specialFeatures ?? "");
    setOfferingPurpose(ws.offeringPurpose ?? "");
    setAssignments(
      ws.assignments.map((a) => ({
        roleType: a.roleType,
        customRoleTitle: a.customRoleTitle,
        assignedUserId: a.assignedUserId,
        assignedGroupId: a.assignedGroupId,
        allowSelfSignup: a.allowSelfSignup,
        notes: a.notes,
      }))
    );
    setModalOpen(true);
  }

  async function handleSignup(id: number) {
    setBusyId(id);
    setFeedback(null);
    const res = await selfSignupWorshipAction(id);
    setBusyId(null);
    setFeedback(
      res.ok
        ? { type: "ok", text: "Dienst übernommen – vielen Dank!" }
        : { type: "err", text: res.error }
    );
    router.refresh();
  }

  async function handleRelease(id: number) {
    setBusyId(id);
    setFeedback(null);
    const res = await releaseWorshipAction(id);
    setBusyId(null);
    setFeedback(
      res.ok
        ? { type: "ok", text: "Dienst wieder freigegeben." }
        : { type: "err", text: res.error }
    );
    router.refresh();
  }

  async function handleSaveService(e: React.FormEvent) {
    e.preventDefault();
    const res = await saveWorshipServiceAction({
      id: editingId,
      title,
      liturgicalDay,
      startLocal: `${datePart}T${startTime}:00`,
      endLocal: `${datePart}T${endTime}:00`,
      location,
      hasCommunion,
      hasBaptism,
      isFamilyService,
      hasChurchCoffee,
      specialFeatures,
      offeringPurpose,
      assignments,
    });
    if (!res.ok) {
      setFeedback({ type: "err", text: res.error });
      return;
    }
    setModalOpen(false);
    setFeedback({ type: "ok", text: "Gottesdienst gespeichert." });
    router.refresh();
  }

  async function handleDeleteService(id: number) {
    const res = await deleteWorshipServiceAction(id);
    if (res.ok) {
      if (selectedServiceId === id) setSelectedServiceId(null);
      setFeedback({ type: "ok", text: "Gottesdienst gelöscht." });
      router.refresh();
    }
  }

  function renderServiceContent(ws: WorshipService, insideModal = false) {
    return (
      <div className="space-y-4">
        <div className="flex flex-col lg:flex-row lg:items-start justify-between gap-4">
          <div className="space-y-2">
            <div className="flex flex-wrap items-center gap-2">
              <Badge variant="primary">
                <Calendar className="w-3 h-3" />
                {formatFullGermanDateTime(ws.startLocal)} – {ws.endLocal.slice(11, 16)} Uhr
              </Badge>
              {ws.liturgicalDay && <Badge variant="gold">{ws.liturgicalDay}</Badge>}
            </div>

            {!insideModal && (
              <h2 className="text-lg sm:text-xl font-bold text-[var(--text-main)]">
                {ws.title}
              </h2>
            )}

            <div className="flex flex-wrap items-center gap-2 text-xs text-[var(--text-muted)]">
              <span className="inline-flex items-center gap-1">
                <MapPin className="w-3.5 h-3.5" />
                {ws.location}
              </span>
            </div>

            <div className="flex flex-wrap gap-1.5 pt-1">
              {ws.hasCommunion && (
                <Badge variant="neutral">
                  <Wine className="w-3 h-3" /> Abendmahl
                </Badge>
              )}
              {ws.hasBaptism && (
                <Badge variant="neutral">
                  <Droplets className="w-3 h-3" /> Taufe
                </Badge>
              )}
              {ws.isFamilyService && (
                <Badge variant="gold">
                  <Users className="w-3 h-3" /> Familiengottesdienst
                </Badge>
              )}
              {ws.hasChurchCoffee && (
                <Badge variant="accent">
                  <Coffee className="w-3 h-3" /> Kirchenkaffee
                </Badge>
              )}
              {ws.specialFeatures && (
                <Badge variant="neutral">{ws.specialFeatures}</Badge>
              )}
            </div>
          </div>

          <div className="flex flex-col sm:flex-row lg:flex-col items-stretch sm:items-center lg:items-end gap-2 shrink-0">
            {ws.offeringPurpose && (
              <div className="px-3.5 py-2 rounded-xl bg-[var(--bg-subtle)] border border-[var(--border-soft)] text-right">
                <div className="text-[10px] font-bold uppercase tracking-wider text-[var(--text-muted)]">
                  Kollekte
                </div>
                <div className="text-xs font-semibold text-[var(--text-main)]">
                  {ws.offeringPurpose}
                </div>
              </div>
            )}
            {user.canPlanWorship && (
              <div className="flex items-center gap-1.5">
                <Button
                  variant="outline"
                  size="sm"
                  onClick={() => {
                    if (insideModal) setSelectedServiceId(null);
                    openEditModal(ws);
                  }}
                >
                  <Edit3 className="w-3.5 h-3.5" />
                  <span>Bearbeiten</span>
                </Button>
                <Button
                  variant="ghost"
                  size="sm"
                  aria-label="Gottesdienst löschen"
                  onClick={() => handleDeleteService(ws.id)}
                >
                  <Trash2 className="w-3.5 h-3.5 text-[var(--danger)]" />
                </Button>
              </div>
            )}
          </div>
        </div>

        <div
          className={`grid grid-cols-1 sm:grid-cols-2 ${
            insideModal ? "gap-3" : "lg:grid-cols-3 gap-3"
          } pt-3 border-t border-[var(--border-soft)]`}
        >
          {ws.assignments.map((a) => {
            const assignee = a.assignedGroupName || a.assignedUserDisplayName;
            const isMine = a.assignedUserId === user.userId;
            return (
              <div
                key={a.id}
                className="flex items-center justify-between gap-3 p-3 rounded-xl border border-[var(--border-soft)] bg-[var(--bg-subtle)]/40"
              >
                <div className="min-w-0">
                  <div className="text-[11px] font-semibold text-[var(--text-muted)]">
                    {formatServiceRoleName(a.roleType, a.customRoleTitle)}
                  </div>
                  <div
                    className={`text-sm font-semibold truncate ${
                      assignee
                        ? "text-[var(--text-main)]"
                        : "text-[var(--brand-accent-text)]"
                    }`}
                  >
                    {assignee ?? "Offen"}
                  </div>
                  {a.notes && (
                    <div className="text-[11px] text-[var(--text-muted)] truncate">
                      {a.notes}
                    </div>
                  )}
                </div>

                {assignee ? (
                  isMine || (user.canPlanWorship && a.assignedUserId) ? (
                    <Button
                      variant="outline"
                      size="sm"
                      disabled={busyId === a.id}
                      onClick={() => handleRelease(a.id)}
                    >
                      Freigeben
                    </Button>
                  ) : (
                    <Badge variant="primary">
                      <CheckCircle2 className="w-3 h-3" /> Bestätigt
                    </Badge>
                  )
                ) : a.allowSelfSignup ? (
                  <Button
                    size="sm"
                    disabled={busyId === a.id}
                    onClick={() => handleSignup(a.id)}
                  >
                    Übernehmen
                  </Button>
                ) : (
                  <Badge variant="neutral">Pfarramt</Badge>
                )}
              </div>
            );
          })}
        </div>
      </div>
    );
  }

  return (
    <div className="space-y-6">
      <PageHeader
        overline="Liturgischer Plan"
        title="Gottesdienste"
        subtitle="Kommende Gottesdienste im Kirchenjahr sowie offene und bestätigte Dienste."
        actions={
          <>
            <button
              type="button"
              onClick={() => {
                setOpenSlotsRoleFilter("all");
                setOpenSlotsModalOpen(true);
              }}
              title="Alle offenen Dienste anzeigen"
              className="cursor-pointer rounded-full hover:ring-2 hover:ring-[var(--brand-accent)]/40 transition-shadow"
            >
              <Badge variant={openSlotsCount > 0 ? "accent" : "success"}>
                <HandHeart className="w-3.5 h-3.5" />
                <span>{openSlotsCount} offene Dienste</span>
              </Badge>
            </button>

            {user.canPlanWorship && (
              <Button onClick={openCreateModal} size="md">
                <Plus className="w-4 h-4" />
                <span>Gottesdienst planen</span>
              </Button>
            )}
          </>
        }
      />

      <FilterBar>
        <SegmentedControl
          value={viewMode}
          onChange={setViewMode}
          options={[
            {
              value: "month",
              label: "Monatsübersicht",
              icon: <Calendar className="w-3.5 h-3.5" />,
            },
            {
              value: "list",
              label: "Liste",
              icon: <List className="w-3.5 h-3.5" />,
            },
          ]}
        />

        {viewMode === "list" && (
          <SegmentedControl
            value={filterMode}
            onChange={setFilterMode}
            options={[
              { value: "upcoming", label: "Kommende" },
              { value: "all", label: `Alle (${services.length})` },
            ]}
          />
        )}
      </FilterBar>

      {feedback && (
        <div
          className={`px-4 py-3 rounded-xl text-sm font-medium ${
            feedback.type === "ok"
              ? "bg-[var(--success-soft)] text-[var(--success)]"
              : "bg-[var(--danger-soft)] text-[var(--danger)]"
          }`}
        >
          {feedback.text}
        </div>
      )}

      {viewMode === "month" ? (
        <WorshipMonthCalendar
          services={services}
          onSelectService={(ws) => setSelectedServiceId(ws.id)}
          onOpenSlotsClick={() => {
            setOpenSlotsRoleFilter("all");
            setOpenSlotsModalOpen(true);
          }}
        />
      ) : (
        <div className="space-y-5">
          {shown.map((ws) => (
            <Card key={ws.id}>{renderServiceContent(ws, false)}</Card>
          ))}
        </div>
      )}

      {/* Offene Dienste Modal */}
      <Modal
        open={openSlotsModalOpen}
        onClose={() => setOpenSlotsModalOpen(false)}
        title="Offene Dienste"
        subtitle={
          openSlotsCount > 0
            ? `${openSlotsCount} ${
                openSlotsCount === 1 ? "offener Dienst" : "offene Dienste"
              } zur Übernahme`
            : "Alle kommenden Dienste sind besetzt"
        }
        maxWidth="max-w-2xl"
      >
        <div className="space-y-4">
          {uniqueOpenRoles.length > 1 && (
            <div className="flex flex-wrap items-center gap-1.5">
              <button
                type="button"
                onClick={() => setOpenSlotsRoleFilter("all")}
                className={`px-3 py-1 rounded-full text-xs font-semibold border cursor-pointer transition-colors ${
                  openSlotsRoleFilter === "all"
                    ? "bg-[var(--brand-primary)] text-white border-transparent"
                    : "bg-[var(--bg-canvas)] text-[var(--text-muted)] border-[var(--border-soft)] hover:text-[var(--text-main)]"
                }`}
              >
                Alle ({openSlotsCount})
              </button>
              {uniqueOpenRoles.map((roleName) => (
                <button
                  key={roleName}
                  type="button"
                  onClick={() => setOpenSlotsRoleFilter(roleName)}
                  className={`px-3 py-1 rounded-full text-xs font-semibold border cursor-pointer transition-colors ${
                    openSlotsRoleFilter === roleName
                      ? "bg-[var(--brand-primary)] text-white border-transparent"
                      : "bg-[var(--bg-canvas)] text-[var(--text-muted)] border-[var(--border-soft)] hover:text-[var(--text-main)]"
                  }`}
                >
                  {roleName}
                </button>
              ))}
            </div>
          )}

          {groupedOpenSlots.length === 0 ? (
            <div className="py-8 text-center text-sm text-[var(--text-muted)] flex flex-col items-center gap-2">
              <CheckCircle2 className="w-7 h-7 text-[var(--success)]" />
              <span>Aktuell sind alle Gottesdienst-Dienste besetzt. Vielen Dank!</span>
            </div>
          ) : (
            <div className="space-y-4">
              {groupedOpenSlots.map((dateGroup) => (
                <div
                  key={dateGroup.dateStr}
                  className="rounded-[14px] border border-[var(--border-soft)] bg-[var(--bg-canvas)] overflow-hidden"
                >
                  <div className="px-4 py-2.5 bg-[var(--bg-warm-tint)] border-b border-[var(--border-soft)] flex items-center justify-between gap-2">
                    <span className="inline-flex items-center gap-2 text-xs font-bold text-[var(--text-main)]">
                      <Calendar className="w-3.5 h-3.5 text-[var(--brand-primary)]" />
                      <span>{dateGroup.dateLabel}</span>
                    </span>
                    <Badge variant="accent">
                      {dateGroup.items.length}{" "}
                      {dateGroup.items.length === 1 ? "Dienst offen" : "Dienste offen"}
                    </Badge>
                  </div>

                  <div className="divide-y divide-[var(--border-soft)] px-4">
                    {dateGroup.items.map(({ service, assignment, roleName }) => (
                      <div
                        key={assignment.id}
                        className="py-3 flex flex-col sm:flex-row sm:items-center justify-between gap-3"
                      >
                        <div className="min-w-0 space-y-0.5">
                          <div className="flex flex-wrap items-center gap-2">
                            <span className="text-sm font-bold text-[var(--text-main)]">
                              {roleName}
                            </span>
                            {assignment.notes && (
                              <Badge variant="neutral">{assignment.notes}</Badge>
                            )}
                          </div>
                          <button
                            type="button"
                            onClick={() => {
                              setOpenSlotsModalOpen(false);
                              setSelectedServiceId(service.id);
                            }}
                            className="text-left text-xs text-[var(--text-muted)] hover:text-[var(--brand-primary)] cursor-pointer block truncate"
                          >
                            {service.startLocal.slice(11, 16)} Uhr ·{" "}
                            <span className="font-semibold underline decoration-[var(--border-strong)]">
                              {service.title}
                            </span>
                          </button>
                        </div>

                        <Button
                          size="sm"
                          disabled={busyId === assignment.id}
                          onClick={() => handleSignup(assignment.id)}
                          className="shrink-0"
                        >
                          {busyId === assignment.id ? "…" : "Übernehmen"}
                        </Button>
                      </div>
                    ))}
                  </div>
                </div>
              ))}
            </div>
          )}
        </div>
      </Modal>

      {/* Gottesdienst Detail Modal (opened from Month Calendar click) */}
      <Modal
        open={selectedService !== null}
        onClose={() => setSelectedServiceId(null)}
        title={selectedService?.title ?? "Gottesdienst"}
        subtitle={selectedService?.liturgicalDay ?? undefined}
        maxWidth="max-w-3xl"
      >
        {selectedService && renderServiceContent(selectedService, true)}
      </Modal>

      {/* Create / Edit Worship Service Modal */}
      <Modal
        open={modalOpen}
        onClose={() => setModalOpen(false)}
        title={editingId ? "Gottesdienst bearbeiten" : "Neuen Gottesdienst planen"}
        maxWidth="max-w-2xl"
      >
        <form onSubmit={handleSaveService} className="space-y-4">
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <div className="sm:col-span-2">
              <FieldLabel>Titel *</FieldLabel>
              <Input
                type="text"
                required
                value={title}
                onChange={(e) => setTitle(e.target.value)}
              />
            </div>
            <div>
              <FieldLabel>Sonntag / Feiertag im Kirchenjahr</FieldLabel>
              <Input
                type="text"
                value={liturgicalDay}
                onChange={(e) => setLiturgicalDay(e.target.value)}
                placeholder="z. B. 3. Sonntag nach Trinitatis"
              />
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
              <FieldLabel>Datum</FieldLabel>
              <Input
                type="date"
                required
                value={datePart}
                onChange={(e) => setDatePart(e.target.value)}
              />
            </div>
            <div className="grid grid-cols-2 gap-2">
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
              <FieldLabel>Kollekte</FieldLabel>
              <Input
                type="text"
                value={offeringPurpose}
                onChange={(e) => setOfferingPurpose(e.target.value)}
              />
            </div>
            <div>
              <FieldLabel>Besonderheiten</FieldLabel>
              <Input
                type="text"
                value={specialFeatures}
                onChange={(e) => setSpecialFeatures(e.target.value)}
              />
            </div>
          </div>

          <div className="flex flex-wrap gap-3 pt-1">
            {[
              { label: "Abendmahl", val: hasCommunion, set: setHasCommunion },
              { label: "Taufe", val: hasBaptism, set: setHasBaptism },
              { label: "Familiengottesdienst", val: isFamilyService, set: setIsFamilyService },
              { label: "Kirchenkaffee", val: hasChurchCoffee, set: setHasChurchCoffee },
            ].map((flag) => (
              <label
                key={flag.label}
                className="inline-flex items-center gap-2 text-xs font-semibold px-3 py-1.5 rounded-lg border border-[var(--border-soft)] cursor-pointer"
              >
                <input
                  type="checkbox"
                  checked={flag.val}
                  onChange={(e) => flag.set(e.target.checked)}
                  className="accent-[var(--brand-primary)]"
                />
                <span>{flag.label}</span>
              </label>
            ))}
          </div>

          <div className="border-t border-[var(--border-soft)] pt-3 space-y-2">
            <div className="flex items-center justify-between">
              <span className="text-xs font-bold uppercase tracking-wider text-[var(--text-muted)]">
                Dienste &amp; Besetzung
              </span>
              <Button
                type="button"
                variant="outline"
                size="sm"
                onClick={() =>
                  setAssignments((prev) => [
                    ...prev,
                    { roleType: "Sonstiges", customRoleTitle: "", allowSelfSignup: true },
                  ])
                }
              >
                + Dienst hinzufügen
              </Button>
            </div>

            {assignments.map((a, idx) => (
              <div
                key={idx}
                className="grid grid-cols-1 sm:grid-cols-12 gap-2 p-2.5 rounded-xl bg-[var(--bg-subtle)]/50 border border-[var(--border-soft)] items-center"
              >
                <select
                  value={a.roleType}
                  onChange={(e) => {
                    const next = [...assignments];
                    next[idx] = { ...a, roleType: e.target.value as ServiceRoleType };
                    setAssignments(next);
                  }}
                  className="sm:col-span-3 h-8 px-2 rounded-lg bg-[var(--bg-surface)] border border-[var(--border-soft)] text-xs"
                >
                  {ROLE_TYPES.map((rt) => (
                    <option key={rt} value={rt}>
                      {rt}
                    </option>
                  ))}
                </select>

                <select
                  value={a.assignedUserId ?? ""}
                  onChange={(e) => {
                    const next = [...assignments];
                    next[idx] = {
                      ...a,
                      assignedUserId: e.target.value || null,
                      assignedGroupId: e.target.value ? null : a.assignedGroupId,
                    };
                    setAssignments(next);
                  }}
                  className="sm:col-span-4 h-8 px-2 rounded-lg bg-[var(--bg-surface)] border border-[var(--border-soft)] text-xs"
                >
                  <option value="">– Person offen –</option>
                  {users.map((u) => (
                    <option key={u.id} value={u.id}>
                      {u.displayName}
                    </option>
                  ))}
                </select>

                <select
                  value={a.assignedGroupId ?? ""}
                  onChange={(e) => {
                    const next = [...assignments];
                    next[idx] = {
                      ...a,
                      assignedGroupId: e.target.value ? Number(e.target.value) : null,
                      assignedUserId: e.target.value ? null : a.assignedUserId,
                    };
                    setAssignments(next);
                  }}
                  className="sm:col-span-3 h-8 px-2 rounded-lg bg-[var(--bg-surface)] border border-[var(--border-soft)] text-xs"
                >
                  <option value="">– Gruppe –</option>
                  {groups.map((g) => (
                    <option key={g.id} value={g.id}>
                      {g.name}
                    </option>
                  ))}
                </select>

                <div className="sm:col-span-2 flex items-center justify-end gap-2">
                  <label className="text-[11px] flex items-center gap-1 cursor-pointer">
                    <input
                      type="checkbox"
                      checked={a.allowSelfSignup}
                      onChange={(e) => {
                        const next = [...assignments];
                        next[idx] = { ...a, allowSelfSignup: e.target.checked };
                        setAssignments(next);
                      }}
                    />
                    <span>Offen</span>
                  </label>
                  <button
                    type="button"
                    onClick={() =>
                      setAssignments((prev) => prev.filter((_, i) => i !== idx))
                    }
                    className="text-[var(--danger)] text-xs px-1 cursor-pointer"
                  >
                    ✕
                  </button>
                </div>
              </div>
            ))}
          </div>

          <div className="flex justify-end gap-2 pt-3 border-t border-[var(--border-soft)]">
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
