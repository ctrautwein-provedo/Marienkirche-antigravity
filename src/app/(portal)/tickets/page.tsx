import { redirect } from "next/navigation";
import { TicketsClient } from "@/components/tickets/TicketsClient";
import { getParishStore } from "@/lib/data";

export const dynamic = "force-dynamic";

export default async function TicketsPage({
  searchParams,
}: {
  searchParams: Promise<{ neu?: string }>;
}) {
  const store = getParishStore();
  const user = await store.getCurrentUser();
  if (!user) redirect("/login");

  const sp = await searchParams;
  const [tickets, members, groups, settings] = await Promise.all([
    store.getTicketsForUser(user),
    store.getApprovedProfiles(),
    store.getAllGroups(),
    store.getTicketSettings(),
  ]);

  return (
    <TicketsClient
      user={user}
      tickets={tickets}
      members={members}
      groups={groups}
      settings={settings}
      openCreateOnLoad={sp.neu === "1"}
    />
  );
}
