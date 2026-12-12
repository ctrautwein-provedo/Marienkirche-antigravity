import { ShieldAlert } from "lucide-react";
import { redirect } from "next/navigation";
import { AdminClient } from "@/components/admin/AdminClient";
import { Card } from "@/components/ui/Card";
import { getParishStore } from "@/lib/data";

export const dynamic = "force-dynamic";

export default async function VerwaltungPage() {
  const store = getParishStore();
  const user = await store.getCurrentUser();
  if (!user) redirect("/login");

  if (!user.canApproveRegistrations && !user.isAdmin) {
    return (
      <Card className="max-w-lg mx-auto text-center py-10 space-y-2">
        <ShieldAlert className="w-8 h-8 text-[var(--danger)] mx-auto" />
        <h1 className="text-lg font-bold">Kein Zugriff</h1>
        <p className="text-sm text-[var(--text-muted)]">
          Dieser Bereich ist nur für Admins, Kirchenvorstand und berechtigte Mitarbeiter
          zugänglich.
        </p>
      </Card>
    );
  }

  const [requests, allProfiles, invitations, outbox, groups] = await Promise.all([
    store.getRegistrationRequests(),
    user.isAdmin ? store.getAllProfilesForAdmin() : Promise.resolve([]),
    user.isAdmin ? store.getInvitations(user) : Promise.resolve([]),
    user.isAdmin ? store.getOutboxEmails(user) : Promise.resolve([]),
    store.getAllGroups(),
  ]);

  return (
    <AdminClient
      user={user}
      requests={requests}
      allProfiles={allProfiles}
      invitations={invitations}
      outbox={outbox}
      groups={groups}
    />
  );
}
