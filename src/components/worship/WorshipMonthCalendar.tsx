"use client";

import {
  Calendar,
  CheckCircle2,
  ChevronLeft,
  ChevronRight,
  Clock,
  Coffee,
  Droplets,
  MapPin,
  Music,
  Sparkles,
  User,
  Users,
  Wine,
} from "lucide-react";
import { useMemo, useState } from "react";
import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Card } from "@/components/ui/Card";
import {
  buildWorshipMonthGrid,
  countOpenSelfSignupSlots,
  getInitialWorshipMonth,
} from "@/lib/calendar/worship-month";
import { formatFullGermanDateTime } from "@/lib/format";
import { WorshipService } from "@/lib/types";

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

const WEEKDAYS = ["Mo", "Di", "Mi", "Do", "Fr", "Sa", "So"];

export function WorshipMonthCalendar({
  services,
  onSelectService,
  onOpenSlotsClick,
}: {
  services: WorshipService[];
  onSelectService: (service: WorshipService) => void;
  onOpenSlotsClick?: () => void;
}) {
  const todayStr = new Date().toISOString().slice(0, 10);
  const initialMonth = useMemo(
    () => getInitialWorshipMonth(services, todayStr),
    [services, todayStr]
  );

  const [monthYear, setMonthYear] = useState(initialMonth);
  const [hoveredId, setHoveredId] = useState<number | null>(null);

  const cells = useMemo(
    () => buildWorshipMonthGrid(monthYear.year, monthYear.month, services),
    [monthYear.year, monthYear.month, services]
  );

  const monthServices = useMemo(() => {
    const prefix = `${monthYear.year}-${String(monthYear.month).padStart(2, "0")}-`;
    return services
      .filter((s) => s.startLocal.startsWith(prefix))
      .sort((a, b) => a.startLocal.localeCompare(b.startLocal));
  }, [monthYear.year, monthYear.month, services]);

  const monthOpenSlots = useMemo(
    () => monthServices.reduce((sum, s) => sum + countOpenSelfSignupSlots(s), 0),
    [monthServices]
  );

  function shiftMonth(delta: number) {
    setHoveredId(null);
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
    <Card padding="md" className="overflow-visible">
      {/* Month Header */}
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 mb-5">
        <div className="flex flex-wrap items-center gap-2.5">
          <h2 className="text-xl font-bold tracking-tight text-[var(--text-main)]">
            {MONTH_NAMES[monthYear.month - 1]} {monthYear.year}
          </h2>
          <Badge variant="primary">
            <Calendar className="w-3 h-3" />
            <span>
              {monthServices.length}{" "}
              {monthServices.length === 1 ? "Gottesdienst" : "Gottesdienste"}
            </span>
          </Badge>
          {monthOpenSlots > 0 &&
            (onOpenSlotsClick ? (
              <button
                type="button"
                onClick={onOpenSlotsClick}
                title="Alle offenen Dienste anzeigen"
                className="cursor-pointer rounded-full hover:ring-2 hover:ring-[var(--brand-accent)]/40 transition-shadow"
              >
                <Badge variant="accent">{monthOpenSlots} offene Dienste</Badge>
              </button>
            ) : (
              <Badge variant="accent">{monthOpenSlots} offene Dienste</Badge>
            ))}
        </div>

        <div className="flex items-center gap-1.5">
          <Button
            variant="outline"
            size="sm"
            onClick={() => {
              setHoveredId(null);
              setMonthYear(getInitialWorshipMonth(services, todayStr));
            }}
          >
            Nächster GD
          </Button>
          <Button
            variant="outline"
            size="sm"
            aria-label="Vorheriger Monat"
            onClick={() => shiftMonth(-1)}
          >
            <ChevronLeft className="w-4 h-4" />
          </Button>
          <Button
            variant="outline"
            size="sm"
            aria-label="Nächster Monat"
            onClick={() => shiftMonth(1)}
          >
            <ChevronRight className="w-4 h-4" />
          </Button>
        </div>
      </div>

      {/* Desktop 7-Column Month Grid */}
      <div className="hidden sm:block overflow-visible">
        <div className="grid grid-cols-7 gap-2 pb-2 text-center text-[11px] font-bold uppercase tracking-wider">
          {WEEKDAYS.map((wd, i) => (
            <div
              key={wd}
              className={
                i === 6
                  ? "text-[var(--brand-accent-text)]"
                  : "text-[var(--text-muted)]"
              }
            >
              {wd}
            </div>
          ))}
        </div>

        <div className="grid grid-cols-7 gap-2 overflow-visible">
          {cells.map((cell, idx) => {
            const hasHovered = cell.services.some((s) => s.id === hoveredId);
            const isToday = cell.dateStr === todayStr;

            return (
              <div
                key={cell.dateStr ?? `empty-${idx}`}
                className={`relative min-h-[118px] rounded-[14px] p-2 border transition-colors overflow-visible ${
                  hasHovered ? "z-30" : "z-0"
                } ${
                  !cell.dateStr
                    ? "border-transparent bg-transparent"
                    : cell.isSunday
                    ? "bg-[var(--bg-warm-tint)] border-[var(--border-soft)]"
                    : "bg-[var(--bg-canvas)] border-[var(--border-soft)]"
                }`}
              >
                {cell.dayNum !== null && (
                  <div className="flex items-center justify-between mb-1.5">
                    <span
                      className={`inline-flex items-center justify-center w-6 h-6 rounded-full text-xs font-bold ${
                        isToday
                          ? "bg-[var(--brand-primary)] text-white"
                          : cell.isSunday
                          ? "text-[var(--brand-accent-text)]"
                          : "text-[var(--text-muted)]"
                      }`}
                    >
                      {cell.dayNum}
                    </span>
                    {cell.isSunday && cell.services.length > 0 && (
                      <span className="text-[10px] font-semibold text-[var(--brand-gold-text)]">
                        Sonntag
                      </span>
                    )}
                  </div>
                )}

                <div className="space-y-1.5">
                  {cell.services.map((ws) => {
                    const openCount = countOpenSelfSignupSlots(ws);
                    const isHovered = hoveredId === ws.id;
                    const pastor = ws.assignments.find(
                      (a) => a.roleType === "Pfarrperson"
                    )?.assignedUserDisplayName;
                    const music = ws.assignments
                      .filter((a) => a.roleType === "Musik")
                      .map((a) => a.assignedGroupName || a.assignedUserDisplayName)
                      .filter(Boolean)
                      .join(", ");

                    const horizAlign =
                      cell.columnIndex <= 1
                        ? "left-0"
                        : cell.columnIndex >= 5
                        ? "right-0"
                        : "left-1/2 -translate-x-1/2";
                    const vertAlign =
                      cell.rowIndex === 0 ? "top-full mt-2" : "bottom-full mb-2";

                    return (
                      <div
                        key={ws.id}
                        className="relative"
                        onMouseEnter={() => setHoveredId(ws.id)}
                        onMouseLeave={() =>
                          setHoveredId((cur) => (cur === ws.id ? null : cur))
                        }
                      >
                        <button
                          type="button"
                          onClick={() => onSelectService(ws)}
                          onFocus={() => setHoveredId(ws.id)}
                          onBlur={() =>
                            setHoveredId((cur) => (cur === ws.id ? null : cur))
                          }
                          className={`w-full text-left p-2 rounded-xl border transition-all duration-150 cursor-pointer ${
                            isHovered
                              ? "scale-[1.04] shadow-lg bg-[var(--bg-surface)] border-[var(--brand-primary)] ring-2 ring-[var(--brand-primary)]/20"
                              : "bg-[var(--bg-surface)] border-[var(--border-soft)] hover:border-[var(--brand-primary)]/60"
                          }`}
                        >
                          <div className="flex items-center justify-between gap-1.5 mb-0.5">
                            <span className="text-[11px] font-bold text-[var(--brand-primary-text)]">
                              {ws.startLocal.slice(11, 16)} Uhr
                            </span>
                            <span
                              className={`w-2 h-2 rounded-full shrink-0 ${
                                openCount > 0
                                  ? "bg-[var(--brand-accent)]"
                                  : "bg-[var(--brand-primary)]"
                              }`}
                              title={
                                openCount > 0
                                  ? `${openCount} offene Dienste`
                                  : "Alle Dienste besetzt"
                              }
                            />
                          </div>

                          <div className="text-xs font-bold text-[var(--text-main)] line-clamp-2 leading-snug">
                            {ws.title}
                          </div>

                          {(ws.hasCommunion ||
                            ws.hasBaptism ||
                            ws.isFamilyService ||
                            ws.hasChurchCoffee) && (
                            <div className="flex items-center gap-1.5 mt-1.5 text-[var(--text-muted)]">
                              {ws.hasCommunion && <Wine className="w-3 h-3" />}
                              {ws.hasBaptism && <Droplets className="w-3 h-3" />}
                              {ws.isFamilyService && <Users className="w-3 h-3" />}
                              {ws.hasChurchCoffee && <Coffee className="w-3 h-3" />}
                            </div>
                          )}
                        </button>

                        {/* Enlarged Mouseover / Focus Detail Card (Stitch Component Style) */}
                        {isHovered && (
                          <div
                            role="tooltip"
                            className={`pointer-events-none absolute z-50 w-80 rounded-[14px] bg-[var(--bg-surface)] border border-[var(--brand-primary)]/45 shadow-2xl p-4 space-y-2.5 ${horizAlign} ${vertAlign}`}
                          >
                            <div className="flex items-center justify-between gap-2">
                              {ws.liturgicalDay ? (
                                <Badge variant="gold">
                                  <Sparkles className="w-3 h-3" />
                                  <span>{ws.liturgicalDay}</span>
                                </Badge>
                              ) : (
                                <Badge variant="primary">Gottesdienst</Badge>
                              )}
                              <Badge variant={openCount > 0 ? "accent" : "success"}>
                                {openCount > 0
                                  ? `${openCount} offen`
                                  : "Alles besetzt"}
                              </Badge>
                            </div>

                            <div>
                              <div className="text-sm font-bold text-[var(--text-main)] leading-snug">
                                {ws.title}
                              </div>
                              <div className="flex items-center gap-1.5 text-xs text-[var(--text-muted)] mt-1">
                                <Clock className="w-3.5 h-3.5 text-[var(--brand-primary)] shrink-0" />
                                <span>
                                  {formatFullGermanDateTime(ws.startLocal)} –{" "}
                                  {ws.endLocal.slice(11, 16)} Uhr
                                </span>
                              </div>
                              <div className="flex items-center gap-1.5 text-xs text-[var(--text-muted)] mt-0.5">
                                <MapPin className="w-3.5 h-3.5 text-[var(--brand-accent)] shrink-0" />
                                <span className="truncate">{ws.location}</span>
                              </div>
                            </div>

                            {(ws.hasCommunion ||
                              ws.hasBaptism ||
                              ws.isFamilyService ||
                              ws.hasChurchCoffee ||
                              ws.specialFeatures) && (
                              <div className="flex flex-wrap gap-1 pt-0.5">
                                {ws.hasCommunion && (
                                  <Badge variant="neutral">Abendmahl</Badge>
                                )}
                                {ws.hasBaptism && <Badge variant="neutral">Taufe</Badge>}
                                {ws.isFamilyService && (
                                  <Badge variant="gold">Familie</Badge>
                                )}
                                {ws.hasChurchCoffee && (
                                  <Badge variant="accent">Kirchenkaffee</Badge>
                                )}
                                {ws.specialFeatures && (
                                  <Badge variant="neutral">{ws.specialFeatures}</Badge>
                                )}
                              </div>
                            )}

                            <div className="pt-2 border-t border-[var(--border-soft)] space-y-1 text-xs">
                              {pastor && (
                                <div className="flex items-center gap-1.5 text-[var(--text-main)]">
                                  <User className="w-3.5 h-3.5 text-[var(--brand-primary)] shrink-0" />
                                  <span className="truncate">Liturgie: {pastor}</span>
                                </div>
                              )}
                              {music && (
                                <div className="flex items-center gap-1.5 text-[var(--text-main)]">
                                  <Music className="w-3.5 h-3.5 text-[var(--brand-primary)] shrink-0" />
                                  <span className="truncate">Musik: {music}</span>
                                </div>
                              )}
                              {ws.offeringPurpose && (
                                <div className="text-[11px] text-[var(--text-muted)] truncate">
                                  Kollekte: {ws.offeringPurpose}
                                </div>
                              )}
                            </div>

                            <div className="pt-1.5 text-[11px] font-semibold text-[var(--brand-primary)] flex items-center justify-between">
                              <span>Klicken für Details &amp; Dienstplan</span>
                              <span>→</span>
                            </div>
                          </div>
                        )}
                      </div>
                    );
                  })}
                </div>
              </div>
            );
          })}
        </div>
      </div>

      {/* Mobile Month Agenda List (< sm) */}
      <div className="sm:hidden space-y-2.5">
        {monthServices.length === 0 ? (
          <p className="text-sm text-[var(--text-muted)] py-6 text-center">
            In diesem Monat sind keine Gottesdienste eingetragen.
          </p>
        ) : (
          monthServices.map((ws) => {
            const openCount = countOpenSelfSignupSlots(ws);
            return (
              <button
                key={ws.id}
                type="button"
                onClick={() => onSelectService(ws)}
                className="w-full text-left p-3.5 rounded-[14px] bg-[var(--bg-canvas)] border border-[var(--border-soft)] hover:border-[var(--brand-primary)] transition-colors space-y-1.5 cursor-pointer"
              >
                <div className="flex items-center justify-between gap-2">
                  <span className="text-xs font-bold text-[var(--brand-primary-text)]">
                    {formatFullGermanDateTime(ws.startLocal)}
                  </span>
                  <Badge variant={openCount > 0 ? "accent" : "success"}>
                    {openCount > 0 ? (
                      `${openCount} offen`
                    ) : (
                      <span className="inline-flex items-center gap-1">
                        <CheckCircle2 className="w-3 h-3" /> Besetzt
                      </span>
                    )}
                  </Badge>
                </div>
                <div className="text-sm font-bold text-[var(--text-main)]">
                  {ws.title}
                </div>
                {ws.liturgicalDay && (
                  <div className="text-xs text-[var(--brand-gold-text)] font-medium">
                    {ws.liturgicalDay}
                  </div>
                )}
              </button>
            );
          })
        )}
      </div>

      {/* Legend */}
      <div className="mt-5 pt-3 border-t border-[var(--border-soft)] flex flex-wrap items-center justify-between gap-3 text-xs text-[var(--text-muted)]">
        <div className="flex flex-wrap items-center gap-4">
          <span className="inline-flex items-center gap-1.5">
            <span className="w-2.5 h-2.5 rounded-full bg-[var(--brand-accent)]" />
            <span>Offene Dienste</span>
          </span>
          <span className="inline-flex items-center gap-1.5">
            <span className="w-2.5 h-2.5 rounded-full bg-[var(--brand-primary)]" />
            <span>Alle Dienste besetzt</span>
          </span>
          <span className="inline-flex items-center gap-1.5">
            <span className="w-3 h-3 rounded bg-[var(--bg-warm-tint)] border border-[var(--border-soft)]" />
            <span>Sonntag</span>
          </span>
        </div>
        <span>Mauszeiger für Vorschau · Klick für Dienstplan</span>
      </div>
    </Card>
  );
}
