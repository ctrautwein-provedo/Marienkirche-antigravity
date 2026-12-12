import { describe, expect, it } from "vitest";
import {
  buildWorshipMonthGrid,
  countOpenSelfSignupSlots,
  getInitialWorshipMonth,
} from "@/lib/calendar/worship-month";
import { WorshipService } from "@/lib/types";

function makeService(
  id: number,
  startLocal: string,
  openSlots = 0
): WorshipService {
  return {
    id,
    title: `Gottesdienst ${id}`,
    liturgicalDay: "Advent",
    startLocal,
    endLocal: startLocal.replace("10:00", "11:00"),
    location: "Marienkirche",
    hasCommunion: false,
    hasBaptism: false,
    isFamilyService: false,
    hasChurchCoffee: false,
    assignments: [
      {
        id: id * 10,
        worshipServiceId: id,
        roleType: "Pfarrperson",
        assignedUserId: "u-1",
        assignedUserDisplayName: "Pfarrerin Kaltofen",
        allowSelfSignup: false,
        status: "Confirmed",
      },
      ...Array.from({ length: openSlots }, (_, idx) => ({
        id: id * 10 + idx + 1,
        worshipServiceId: id,
        roleType: "Kirchner" as const,
        allowSelfSignup: true,
        status: "Open" as const,
      })),
    ],
  };
}

describe("WorshipMonthCalendar helpers", () => {
  it("picks the month of the next upcoming worship service", () => {
    const services = [
      makeService(1, "2026-12-06T10:00:00", 2),
      makeService(2, "2027-01-03T10:00:00", 1),
    ];
    expect(getInitialWorshipMonth(services, "2026-12-12")).toEqual({
      year: 2027,
      month: 1,
    });
    expect(getInitialWorshipMonth(services, "2026-12-01")).toEqual({
      year: 2026,
      month: 12,
    });
  });

  it("places only worship services for the selected month into Monday-first grid", () => {
    const services = [
      makeService(1, "2026-12-06T10:00:00", 2),
      makeService(2, "2026-12-24T15:00:00", 1),
      makeService(3, "2026-12-24T17:00:00", 0),
      makeService(4, "2027-01-03T10:00:00", 1),
    ];
    const grid = buildWorshipMonthGrid(2026, 12, services);
    expect(grid.length % 7).toBe(0);

    const dec6 = grid.find((c) => c.dateStr === "2026-12-06");
    expect(dec6?.isSunday).toBe(true);
    expect(dec6?.services).toHaveLength(1);
    expect(countOpenSelfSignupSlots(dec6!.services[0])).toBe(2);

    const dec24 = grid.find((c) => c.dateStr === "2026-12-24");
    expect(dec24?.services.map((s) => s.id)).toEqual([2, 3]);

    // Jan service must not appear in Dec grid
    const allGridIds = grid.flatMap((c) => c.services.map((s) => s.id));
    expect(allGridIds).not.toContain(4);
  });
});
