import { describe, expect, it } from "vitest";
import {
  expandCalendarEvent,
  occurrenceFromWorshipService,
} from "@/lib/calendar/recurrence";
import { CalendarEvent, WorshipService } from "@/lib/types";

function makeBaseEvent(overrides: Partial<CalendarEvent> = {}): CalendarEvent {
  return {
    id: 1,
    title: "Probe",
    description: "Gemeinsame Probe",
    location: "Pfarrhaus",
    startLocal: "2026-12-02T19:30:00",
    endLocal: "2026-12-02T21:00:00",
    allDay: false,
    category: "Gruppe",
    groupId: 1,
    groupName: "Kantoreichor",
    isPublicToParish: true,
    recurrencePattern: "None",
    recurrenceUntil: null,
    cancelledDates: [],
    ...overrides,
  };
}

describe("RecurrenceEngine", () => {
  it("expands a single non-recurring event within range", () => {
    const ev = makeBaseEvent();
    const res = expandCalendarEvent(ev, "2026-12-01", "2026-12-31");
    expect(res).toHaveLength(1);
    expect(res[0].occurrenceDate).toBe("2026-12-02");
    expect(res[0].startLocal).toBe("2026-12-02T19:30:00");
    expect(res[0].endLocal).toBe("2026-12-02T21:00:00");
  });

  it("expands weekly events and skips cancelled dates", () => {
    const ev = makeBaseEvent({
      recurrencePattern: "Weekly",
      recurrenceUntil: "2026-12-31",
      cancelledDates: ["2026-12-16", "2026-12-30"],
    });
    const res = expandCalendarEvent(ev, "2026-12-01", "2026-12-31");
    expect(res.map((o) => o.occurrenceDate)).toEqual([
      "2026-12-02",
      "2026-12-09",
      "2026-12-23",
    ]);
    expect(res.every((o) => o.isRecurring)).toBe(true);
  });

  it("expands bi-weekly events correctly", () => {
    const ev = makeBaseEvent({
      startLocal: "2026-12-03T18:30:00",
      endLocal: "2026-12-03T19:30:00",
      recurrencePattern: "BiWeekly",
    });
    const res = expandCalendarEvent(ev, "2026-12-01", "2027-01-15");
    expect(res.map((o) => o.occurrenceDate)).toEqual([
      "2026-12-03",
      "2026-12-17",
      "2026-12-31",
      "2027-01-14",
    ]);
  });

  it("clamps MonthlyDate to month end (e.g. 31st in February)", () => {
    const ev = makeBaseEvent({
      startLocal: "2027-01-31T10:00:00",
      endLocal: "2027-01-31T11:00:00",
      recurrencePattern: "MonthlyDate",
    });
    const res = expandCalendarEvent(ev, "2027-01-01", "2027-03-31");
    expect(res.map((o) => o.occurrenceDate)).toEqual([
      "2027-01-31",
      "2027-02-28",
      "2027-03-31",
    ]);
  });

  it("calculates MonthlyNthWeekday (2nd Saturday of month)", () => {
    const ev = makeBaseEvent({
      startLocal: "2026-12-12T09:30:00", // 2nd Saturday in Dec 2026
      endLocal: "2026-12-12T12:00:00",
      recurrencePattern: "MonthlyNthWeekday",
    });
    const res = expandCalendarEvent(ev, "2026-12-01", "2027-02-28");
    expect(res.map((o) => o.occurrenceDate)).toEqual([
      "2026-12-12",
      "2027-01-09",
      "2027-02-13",
    ]);
  });

  it("converts WorshipService to CalendarOccurrence with pastor and music summaries", () => {
    const ws: WorshipService = {
      id: 7,
      title: "Gottesdienst mit Abendmahl",
      liturgicalDay: "2. Advent",
      startLocal: "2026-12-06T10:00:00",
      endLocal: "2026-12-06T11:00:00",
      location: "Marienkirche",
      hasCommunion: true,
      hasBaptism: false,
      isFamilyService: false,
      hasChurchCoffee: true,
      assignments: [
        {
          id: 1,
          worshipServiceId: 7,
          roleType: "Pfarrperson",
          assignedUserDisplayName: "Pfarrerin Kaltofen",
          allowSelfSignup: false,
          status: "Confirmed",
        },
        {
          id: 2,
          worshipServiceId: 7,
          roleType: "Musik",
          assignedGroupName: "Kantoreichor",
          allowSelfSignup: false,
          status: "Confirmed",
        },
      ],
    };

    const occ = occurrenceFromWorshipService(ws);
    expect(occ.isWorshipService).toBe(true);
    expect(occ.pastorSummary).toBe("Pfarrerin Kaltofen");
    expect(occ.musicSummary).toBe("Kantoreichor");
    expect(occ.badges).toContain("Abendmahl");
    expect(occ.badges).toContain("Kirchenkaffee");
  });
});
