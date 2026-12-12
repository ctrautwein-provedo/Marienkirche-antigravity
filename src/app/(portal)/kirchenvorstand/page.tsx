import { ShieldAlert } from "lucide-react";
import { redirect } from "next/navigation";
import { CouncilClient } from "@/components/council/CouncilClient";
import { Card } from "@/components/ui/Card";
import { getParishStore } from "@/lib/data";

export const dynamic = "force-dynamic";

export default async function CouncilPage() {
  const store = getParishStore();
  const user = await store.getCurrentUser();
  if (!user) redirect("/login");

  if (!user.canAccessKirchenvorstand) {
    return (
      <Card className="max-w-lg mx-auto text-center py-10 space-y-2">
        <ShieldAlert className="w-8 h-8 text-[var(--danger)] mx-auto" />
        <h1 className="text-lg font-bold">Kein Zugriff</h1>
        <p className="text-sm text-[var(--text-muted)]">
          Dieser Bereich ist ausschließlich für Mitglieder des Kirchenvorstands und Admins
          zugänglich.
        </p>
      </Card>
    );
  }

  const [meetings, wikiPages, members, tickets] = await Promise.all([
    store.getCouncilMeetings(user),
    store.getAccessibleWikiPages(user),
    store.getApprovedProfiles(),
    store.getTicketsForUser(user),
  ]);

  const kvWikis = wikiPages.filter((w) => w.isKirchenvorstandOnly);
  const kvMembers = members.filter(
    (m) => m.roles.includes("Kirchenvorstand") || m.roles.includes("Admin")
  );
  const openTasks = tickets
    .filter((t) => t.status !== "Closed" && t.status !== "Rejected")
    .slice(0, 6);

  return (
    <CouncilClient
      user={user}
      meetings={meetings}
      kvWikis={kvWikis}
      kvMembers={kvMembers}
      openTasks={openTasks}
    />
  );
}
