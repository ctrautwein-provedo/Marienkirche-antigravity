import { CalendarOccurrence } from "@/lib/types";
import { addDaysToDateOnly } from "@/lib/calendar/recurrence";

function escapeIcsText(input: string): string {
  return input
    .replace(/\\/g, "\\\\")
    .replace(/;/g, "\\;")
    .replace(/,/g, "\\,")
    .replace(/\r\n/g, "\\n")
    .replace(/\n/g, "\\n");
}

function formatIcsDateTime(localIso: string): string {
  const [datePart, timePart = "00:00:00"] = localIso.split("T");
  const dateCompact = datePart.replace(/-/g, "");
  const timeParts = timePart.split(":");
  const hh = (timeParts[0] || "00").padStart(2, "0");
  const mm = (timeParts[1] || "00").padStart(2, "0");
  const ss = (timeParts[2] || "00").padStart(2, "0");
  return `${dateCompact}T${hh}${mm}${ss}`;
}

export function buildIcsCalendar(
  calendarName: string,
  occurrences: readonly CalendarOccurrence[],
  now = new Date()
): string {
  const lines: string[] = [
    "BEGIN:VCALENDAR",
    "VERSION:2.0",
    "PRODID:-//GemeindeApp//Kirchgemeinde Kalender//DE",
    "CALSCALE:GREGORIAN",
    `X-WR-CALNAME:${escapeIcsText(calendarName)}`,
  ];

  const stamp =
    now.toISOString().replace(/[-:]/g, "").split(".")[0] + "Z";

  const sorted = [...occurrences].sort((a, b) =>
    a.startLocal.localeCompare(b.startLocal)
  );

  for (const occ of sorted) {
    lines.push("BEGIN:VEVENT");
    lines.push(`UID:${escapeIcsText(occ.sourceKey)}@gemeindeapp.local`);
    lines.push(`DTSTAMP:${stamp}`);

    if (occ.allDay) {
      const startDate = occ.startLocal.split("T")[0];
      const nextDate = addDaysToDateOnly(startDate, 1);
      lines.push(`DTSTART;VALUE=DATE:${startDate.replace(/-/g, "")}`);
      lines.push(`DTEND;VALUE=DATE:${nextDate.replace(/-/g, "")}`);
    } else {
      lines.push(`DTSTART:${formatIcsDateTime(occ.startLocal)}`);
      lines.push(`DTEND:${formatIcsDateTime(occ.endLocal)}`);
    }

    lines.push(`SUMMARY:${escapeIcsText(occ.title)}`);

    const descParts: string[] = [];
    if (occ.description?.trim()) descParts.push(occ.description.trim());
    if (occ.pastorSummary?.trim()) descParts.push(`Leitung: ${occ.pastorSummary.trim()}`);
    if (occ.musicSummary?.trim()) descParts.push(`Musik: ${occ.musicSummary.trim()}`);
    if (occ.badges.length > 0) descParts.push(`Hinweise: ${occ.badges.join(", ")}`);

    if (descParts.length > 0) {
      lines.push(`DESCRIPTION:${escapeIcsText(descParts.join("\n"))}`);
    }

    if (occ.location?.trim()) {
      lines.push(`LOCATION:${escapeIcsText(occ.location.trim())}`);
    }

    lines.push("END:VEVENT");
  }

  lines.push("END:VCALENDAR");
  return lines.join("\r\n") + "\r\n";
}
