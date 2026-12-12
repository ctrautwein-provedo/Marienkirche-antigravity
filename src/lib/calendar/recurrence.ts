import {
  CalendarEvent,
  CalendarOccurrence,
  RecurrencePattern,
  ServiceAssignment,
  ServiceRoleType,
  WorshipService,
} from "@/lib/types";

export function formatServiceRoleName(
  roleType: ServiceRoleType,
  customRoleTitle?: string | null
): string {
  if (roleType === "Sonstiges" && customRoleTitle?.trim()) {
    return customRoleTitle.trim();
  }
  switch (roleType) {
    case "Pfarrperson":
      return "Pfarrperson";
    case "Kirchner":
      return "Kirchner / Küster";
    case "Lektor":
      return "Lektor / Lektorin";
    case "Musik":
      return "Musik";
    case "Technik":
      return "Technik & Ton";
    case "Kirchenkaffee":
      return "Kirchenkaffee";
    case "Kindergottesdienst":
      return "Kindergottesdienst";
    default:
      return "Weiterer Dienst";
  }
}

function pad2(n: number): string {
  return String(n).padStart(2, "0");
}

/** Parse "YYYY-MM-DD" into year, month (1-12), day (1-31) */
export function parseDateOnly(dateStr: string): { year: number; month: number; day: number } {
  const [y, m, d] = dateStr.split("-").map(Number);
  return { year: y, month: m, day: d };
}

export function formatDateOnly(year: number, month: number, day: number): string {
  return `${year}-${pad2(month)}-${pad2(day)}`;
}

export function compareDateOnly(a: string, b: string): number {
  return a.localeCompare(b);
}

export function addDaysToDateOnly(dateStr: string, days: number): string {
  const { year, month, day } = parseDateOnly(dateStr);
  const dt = new Date(Date.UTC(year, month - 1, day + days));
  return formatDateOnly(dt.getUTCFullYear(), dt.getUTCMonth() + 1, dt.getUTCDate());
}

export function daysInMonth(year: number, month: number): number {
  return new Date(Date.UTC(year, month, 0)).getUTCDate();
}

export function getDayOfWeek(year: number, month: number, day: number): number {
  return new Date(Date.UTC(year, month - 1, day)).getUTCDay(); // 0=Sun..6=Sat
}

function parseLocalDateTimeMs(localIso: string): number {
  // Expected format: YYYY-MM-DDTHH:mm[:ss]
  const [datePart, timePart = "00:00:00"] = localIso.split("T");
  const { year, month, day } = parseDateOnly(datePart);
  const [hh = 0, mm = 0, ss = 0] = timePart.split(":").map(Number);
  return Date.UTC(year, month - 1, day, hh, mm, ss);
}

function formatDateWithTime(dateStr: string, timePart: string, addMs = 0): string {
  const { year, month, day } = parseDateOnly(dateStr);
  const [hh = 0, mm = 0, ss = 0] = timePart.split(":").map(Number);
  const ms = Date.UTC(year, month - 1, day, hh, mm, ss) + addMs;
  const dt = new Date(ms);
  return (
    `${dt.getUTCFullYear()}-${pad2(dt.getUTCMonth() + 1)}-${pad2(dt.getUTCDate())}` +
    `T${pad2(dt.getUTCHours())}:${pad2(dt.getUTCMinutes())}:${pad2(dt.getUTCSeconds())}`
  );
}

function advanceMonthlyDate(anchorDate: string, currentDate: string): string {
  const anchor = parseDateOnly(anchorDate);
  const cur = parseDateOnly(currentDate);
  const nextYear = cur.month === 12 ? cur.year + 1 : cur.year;
  const nextMonth = cur.month === 12 ? 1 : cur.month + 1;
  const day = Math.min(anchor.day, daysInMonth(nextYear, nextMonth));
  return formatDateOnly(nextYear, nextMonth, day);
}

function advanceMonthlyNthWeekday(anchorDate: string, currentDate: string): string {
  const anchor = parseDateOnly(anchorDate);
  const nth = Math.floor((anchor.day - 1) / 7) + 1;
  const targetDow = getDayOfWeek(anchor.year, anchor.month, anchor.day);

  const cur = parseDateOnly(currentDate);
  const nextYear = cur.month === 12 ? cur.year + 1 : cur.year;
  const nextMonth = cur.month === 12 ? 1 : cur.month + 1;
  const dim = daysInMonth(nextYear, nextMonth);

  const matches: string[] = [];
  for (let d = 1; d <= dim; d++) {
    if (getDayOfWeek(nextYear, nextMonth, d) === targetDow) {
      matches.push(formatDateOnly(nextYear, nextMonth, d));
    }
  }

  return matches[Math.min(nth - 1, matches.length - 1)];
}

function advanceDate(
  anchorDate: string,
  currentDate: string,
  pattern: RecurrencePattern
): string {
  switch (pattern) {
    case "Weekly":
      return addDaysToDateOnly(currentDate, 7);
    case "BiWeekly":
      return addDaysToDateOnly(currentDate, 14);
    case "MonthlyDate":
      return advanceMonthlyDate(anchorDate, currentDate);
    case "MonthlyNthWeekday":
      return advanceMonthlyNthWeekday(anchorDate, currentDate);
    default:
      return addDaysToDateOnly(currentDate, 36500);
  }
}

export function expandCalendarEvent(
  ev: CalendarEvent,
  rangeStart: string,
  rangeEnd: string
): CalendarOccurrence[] {
  const results: CalendarOccurrence[] = [];
  if (compareDateOnly(rangeEnd, rangeStart) < 0) return results;

  const startMs = parseLocalDateTimeMs(ev.startLocal);
  const endMs = parseLocalDateTimeMs(ev.endLocal);
  const durationMs = endMs > startMs ? endMs - startMs : 60 * 60 * 1000;

  const [startDate, startTimePart = "00:00:00"] = ev.startLocal.split("T");
  const effectiveEnd =
    ev.recurrenceUntil && compareDateOnly(ev.recurrenceUntil, rangeEnd) < 0
      ? ev.recurrenceUntil
      : rangeEnd;

  const cancelled = new Set(ev.cancelledDates);
  const badges: string[] = [];
  if (ev.recurrencePattern !== "None") badges.push("Serie");
  if (ev.groupName) badges.push(ev.groupName);

  const buildOccurrence = (dateStr: string): CalendarOccurrence => {
    const occStart = formatDateWithTime(dateStr, startTimePart, 0);
    const occEnd = formatDateWithTime(dateStr, startTimePart, durationMs);
    return {
      sourceKey: `ev-${ev.id}-${dateStr.replace(/-/g, "")}`,
      calendarEventId: ev.id,
      worshipServiceId: null,
      groupId: ev.groupId ?? null,
      groupName: ev.groupName ?? null,
      title: ev.title,
      description: ev.description ?? null,
      location: ev.location ?? null,
      startLocal: occStart,
      endLocal: occEnd,
      allDay: ev.allDay,
      isWorshipService: false,
      isRecurring: ev.recurrencePattern !== "None",
      categoryLabel: ev.category,
      badges,
      musicSummary: null,
      pastorSummary: null,
      occurrenceDate: dateStr,
    };
  };

  if (ev.recurrencePattern === "None") {
    if (
      compareDateOnly(startDate, rangeStart) >= 0 &&
      compareDateOnly(startDate, rangeEnd) <= 0 &&
      !cancelled.has(startDate)
    ) {
      results.push(buildOccurrence(startDate));
    }
    return results;
  }

  let current = startDate;
  let guard = 0;
  while (compareDateOnly(current, effectiveEnd) <= 0 && guard < 1500) {
    guard++;
    if (compareDateOnly(current, rangeStart) >= 0 && !cancelled.has(current)) {
      results.push(buildOccurrence(current));
    }
    current = advanceDate(startDate, current, ev.recurrencePattern);
  }

  return results;
}

function formatAssignee(a: ServiceAssignment): string | null {
  if (a.assignedGroupName) return a.assignedGroupName;
  if (a.assignedUserDisplayName) return a.assignedUserDisplayName;
  return null;
}

export function occurrenceFromWorshipService(ws: WorshipService): CalendarOccurrence {
  const badges: string[] = ["Gottesdienst"];
  if (ws.hasCommunion) badges.push("Abendmahl");
  if (ws.hasBaptism) badges.push("Taufe");
  if (ws.isFamilyService) badges.push("Familie");
  if (ws.hasChurchCoffee) badges.push("Kirchenkaffee");
  if (ws.specialFeatures?.trim()) badges.push(ws.specialFeatures.trim());

  const pastor =
    ws.assignments
      .filter((a) => a.roleType === "Pfarrperson")
      .map(formatAssignee)
      .find((s): s is string => Boolean(s)) ?? null;

  const musicList = ws.assignments
    .filter((a) => a.roleType === "Musik")
    .map(formatAssignee)
    .filter((s): s is string => Boolean(s));

  return {
    sourceKey: `ws-${ws.id}`,
    calendarEventId: null,
    worshipServiceId: ws.id,
    groupId: null,
    groupName: null,
    title: ws.title,
    description: ws.liturgicalDay ?? null,
    location: ws.location,
    startLocal: ws.startLocal,
    endLocal: ws.endLocal,
    allDay: false,
    isWorshipService: true,
    isRecurring: false,
    categoryLabel: "Gottesdienst",
    badges,
    musicSummary: musicList.length > 0 ? musicList.join(", ") : null,
    pastorSummary: pastor,
    occurrenceDate: ws.startLocal.split("T")[0],
  };
}
