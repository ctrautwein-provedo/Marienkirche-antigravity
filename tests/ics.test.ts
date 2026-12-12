import { describe, expect, it } from "vitest";
import { buildIcsCalendar } from "@/lib/calendar/ics";
import { CalendarOccurrence } from "@/lib/types";

describe("IcsCalendarBuilder", () => {
  it("builds valid RFC 5545 VCALENDAR with escaped text and all-day/timed events", () => {
    const occurrences: CalendarOccurrence[] = [
      {
        sourceKey: "ev-1-20261205",
        calendarEventId: 1,
        worshipServiceId: null,
        groupId: 1,
        groupName: "Kantoreichor",
        title: "Adventskonzert; Bach, Vivaldi",
        description: "Eintritt frei\nSpende erbeten",
        location: "Marienkirche, Leipzig",
        startLocal: "2026-12-05T16:00:00",
        endLocal: "2026-12-05T17:30:00",
        allDay: false,
        isWorshipService: false,
        isRecurring: false,
        categoryLabel: "Konzert",
        badges: ["Konzert"],
        musicSummary: null,
        pastorSummary: null,
        occurrenceDate: "2026-12-05",
      },
      {
        sourceKey: "ev-2-20261224",
        calendarEventId: 2,
        worshipServiceId: null,
        groupId: null,
        groupName: null,
        title: "Heiligabend",
        description: null,
        location: null,
        startLocal: "2026-12-24T00:00:00",
        endLocal: "2026-12-24T23:59:00",
        allDay: true,
        isWorshipService: false,
        isRecurring: false,
        categoryLabel: "Gemeinde",
        badges: [],
        musicSummary: null,
        pastorSummary: null,
        occurrenceDate: "2026-12-24",
      },
    ];

    const ics = buildIcsCalendar(
      "Marienkirchgemeinde Leipzig-Stötteritz",
      occurrences,
      new Date("2026-12-01T12:00:00.000Z")
    );

    expect(ics).toContain("BEGIN:VCALENDAR");
    expect(ics).toContain("END:VCALENDAR");
    expect(ics).toContain("SUMMARY:Adventskonzert\\; Bach\\, Vivaldi");
    expect(ics).toContain("DESCRIPTION:Eintritt frei\\nSpende erbeten");
    expect(ics).toContain("DTSTART:20261205T160000");
    expect(ics).toContain("DTEND:20261205T173000");
    expect(ics).toContain("DTSTART;VALUE=DATE:20261224");
    expect(ics).toContain("DTEND;VALUE=DATE:20261225");
  });
});
