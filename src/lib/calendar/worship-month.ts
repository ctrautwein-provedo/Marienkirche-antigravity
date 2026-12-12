import { daysInMonth, formatDateOnly, getDayOfWeek } from "@/lib/calendar/recurrence";
import { WorshipService } from "@/lib/types";

export interface WorshipMonthCell {
  dateStr: string | null;
  dayNum: number | null;
  columnIndex: number; // 0=Mo .. 6=So
  rowIndex: number;
  isSunday: boolean;
  services: WorshipService[];
}

export function getInitialWorshipMonth(
  services: readonly WorshipService[],
  todayStr: string
): { year: number; month: number } {
  const sorted = [...services].sort((a, b) => a.startLocal.localeCompare(b.startLocal));
  const next = sorted.find((s) => s.startLocal.slice(0, 10) >= todayStr) ?? sorted[0];
  if (next) {
    const [y, m] = next.startLocal.slice(0, 10).split("-").map(Number);
    if (y && m) return { year: y, month: m };
  }
  const [ty, tm] = todayStr.split("-").map(Number);
  return { year: ty || 2026, month: tm || 12 };
}

export function buildWorshipMonthGrid(
  year: number,
  month: number,
  services: readonly WorshipService[]
): WorshipMonthCell[] {
  const byDate = new Map<string, WorshipService[]>();
  const prefix = `${year}-${String(month).padStart(2, "0")}-`;

  for (const ws of services) {
    const dateStr = ws.startLocal.slice(0, 10);
    if (!dateStr.startsWith(prefix)) continue;
    const list = byDate.get(dateStr) ?? [];
    list.push(ws);
    byDate.set(dateStr, list);
  }

  for (const list of byDate.values()) {
    list.sort((a, b) => a.startLocal.localeCompare(b.startLocal));
  }

  const dim = daysInMonth(year, month);
  const firstDow = (getDayOfWeek(year, month, 1) + 6) % 7; // 0=Mo..6=So
  const totalSlots = Math.ceil((firstDow + dim) / 7) * 7;

  const cells: WorshipMonthCell[] = [];
  for (let idx = 0; idx < totalSlots; idx++) {
    const dayNum = idx - firstDow + 1;
    const valid = dayNum >= 1 && dayNum <= dim;
    const dateStr = valid ? formatDateOnly(year, month, dayNum) : null;
    const columnIndex = idx % 7;
    const rowIndex = Math.floor(idx / 7);
    cells.push({
      dateStr,
      dayNum: valid ? dayNum : null,
      columnIndex,
      rowIndex,
      isSunday: columnIndex === 6,
      services: dateStr ? byDate.get(dateStr) ?? [] : [],
    });
  }

  return cells;
}

export function countOpenSelfSignupSlots(ws: WorshipService): number {
  return ws.assignments.filter(
    (a) => a.allowSelfSignup && !a.assignedUserId && !a.assignedGroupId
  ).length;
}
