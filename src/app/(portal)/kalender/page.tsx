import { redirect } from "next/navigation";
import { CalendarClient } from "@/components/calendar/CalendarClient";
import { addDaysToDateOnly } from "@/lib/calendar/recurrence";
import { getParishStore } from "@/lib/data";

export const dynamic = "force-dynamic";

export default async function CalendarPage() {
  const store = getParishStore();
  const user = await store.getCurrentUser();
  if (!user) redirect("/login");

  const today = new Date().toISOString().slice(0, 10);
  const rangeStart = addDaysToDateOnly(today.slice(0, 8) + "01", -31);
  const rangeEnd = addDaysToDateOnly(today, 210);

  const [occurrences, events, groups, worshipServices] = await Promise.all([
    store.getOccurrencesForUser(user, rangeStart, rangeEnd),
    store.getCalendarEventsForUser(user),
    store.getAllGroups(),
    store.getWorshipServices(),
  ]);

  return (
    <CalendarClient
      user={user}
      occurrences={occurrences}
      events={events}
      groups={groups}
      worshipServices={worshipServices}
    />
  );
}
