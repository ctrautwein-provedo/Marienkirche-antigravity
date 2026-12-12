import { notFound, redirect } from "next/navigation";
import { TicketDetailClient } from "@/components/tickets/TicketDetailClient";
import { Card } from "@/components/ui/Card";
import { getParishStore } from "@/lib/data";

export const dynamic = "force-dynamic";

export default async function TicketDetailPage({
  params,
}: {
  params: Promise<{ id: string }>;
}) {
  const { id } = await params;
  const ticketId = Number(id);
  if (Number.isNaN(ticketId)) notFound();

  const store = getParishStore();
  const user = await store.getCurrentUser();
  if (!user) redirect("/login");

  try {
    const [ticket, members, groups] = await Promise.all([
      store.getTicketById(ticketId, user),
      store.getApprovedProfiles(),
      store.getAllGroups(),
    ]);
    if (!ticket) notFound();

    return (
      <TicketDetailClient
        user={user}
        ticket={ticket}
        members={members}
        groups={groups}
      />
    );
  } catch {
    return (
      <Card>
        <h1 className="text-lg font-bold">Vertrauliches Ticket</h1>
        <p className="text-sm text-[var(--text-muted)] mt-1">
          Dieses Ticket ist vertraulich und nur für Beteiligte sichtbar.
        </p>
      </Card>
    );
  }
}
