import { NextResponse } from "next/server";
import { buildIcsCalendar } from "@/lib/calendar/ics";
import { addDaysToDateOnly } from "@/lib/calendar/recurrence";
import { getParishStore } from "@/lib/data";
import { getParishBranding } from "@/lib/supabase/config";

export async function GET(request: Request) {
  const store = getParishStore();
  const user = await store.getCurrentUser();
  if (!user) {
    return NextResponse.json({ error: "Unauthorized" }, { status: 401 });
  }

  const { searchParams } = new URL(request.url);
  const filterParam = searchParams.get("filter") || "all";

  const today = new Date().toISOString().slice(0, 10);
  const start = addDaysToDateOnly(today, -30);
  const end = addDaysToDateOnly(today, 270);

  const occurrences = await store.getOccurrencesForUser(user, start, end, {
    includeWorship: filterParam !== "groups",
    onlyMyGroups: filterParam === "groups",
  });

  const ics = buildIcsCalendar(getParishBranding().name, occurrences);

  return new NextResponse(ics, {
    status: 200,
    headers: {
      "Content-Type": "text/calendar; charset=utf-8",
      "Content-Disposition": 'attachment; filename="gemeindekalender.ics"',
      "Cache-Control": "no-store",
    },
  });
}
