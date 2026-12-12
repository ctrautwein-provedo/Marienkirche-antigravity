const MONTHS_SHORT = [
  "JAN",
  "FEB",
  "MÄR",
  "APR",
  "MAI",
  "JUN",
  "JUL",
  "AUG",
  "SEP",
  "OKT",
  "NOV",
  "DEZ",
];

const WEEKDAYS_SHORT = ["So", "Mo", "Di", "Mi", "Do", "Fr", "Sa"];
const WEEKDAYS_LONG = [
  "Sonntag",
  "Montag",
  "Dienstag",
  "Mittwoch",
  "Donnerstag",
  "Freitag",
  "Samstag",
];

export function formatLocalDateParts(localIso: string): {
  dateStr: string;
  day: string;
  monthShort: string;
  monthNum: string;
  year: string;
  time: string;
  weekdayShort: string;
  weekdayLong: string;
} {
  const [datePart, timePart = "00:00:00"] = localIso.split("T");
  const [y, m, d] = datePart.split("-").map(Number);
  const dt = new Date(Date.UTC(y, (m || 1) - 1, d || 1));
  const dow = dt.getUTCDay();
  const hhmm = timePart.slice(0, 5);
  return {
    dateStr: `${String(d).padStart(2, "0")}.${String(m).padStart(2, "0")}.${y}`,
    day: String(d).padStart(2, "0"),
    monthShort: MONTHS_SHORT[(m || 1) - 1] ?? "JAN",
    monthNum: String(m).padStart(2, "0"),
    year: String(y),
    time: hhmm,
    weekdayShort: WEEKDAYS_SHORT[dow],
    weekdayLong: WEEKDAYS_LONG[dow],
  };
}

export function formatShortGermanDateTime(localIso: string): string {
  const p = formatLocalDateParts(localIso);
  return `${p.day}.${p.monthNum}. · ${p.time} Uhr`;
}

export function formatFullGermanDateTime(localIso: string): string {
  const p = formatLocalDateParts(localIso);
  return `${p.weekdayLong}, ${p.dateStr} · ${p.time} Uhr`;
}

export function formatIsoTimestamp(iso: string): string {
  const dt = new Date(iso);
  if (Number.isNaN(dt.getTime())) return iso;
  return dt.toLocaleString("de-DE", {
    day: "2-digit",
    month: "2-digit",
    year: "numeric",
    hour: "2-digit",
    minute: "2-digit",
  });
}

export function formatTimeOnly(iso: string): string {
  const dt = new Date(iso);
  if (Number.isNaN(dt.getTime())) return "";
  return dt.toLocaleTimeString("de-DE", {
    hour: "2-digit",
    minute: "2-digit",
  });
}
