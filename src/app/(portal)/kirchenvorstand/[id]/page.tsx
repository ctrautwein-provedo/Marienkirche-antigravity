import { ShieldAlert } from "lucide-react";
import { notFound, redirect } from "next/navigation";
import { CouncilDetailClient } from "@/components/council/CouncilDetailClient";
import { Card } from "@/components/ui/Card";
import { getParishStore } from "@/lib/data";

export const dynamic = "force-dynamic";

export default async function CouncilDetailPage({
  params,
}: {
  params: Promise<{ id: string }>;
}) {
  const { id } = await params;
  const meetingId = Number(id);
  if (Number.isNaN(meetingId)) notFound();

  const store = getParishStore();
  const user = await store.getCurrentUser();
  if (!user) redirect("/login");

  if (!user.canAccessKirchenvorstand) {
    return (
      <Card className="max-w-lg mx-auto text-center py-10 space-y-2">
        <ShieldAlert className="w-8 h-8 text-[var(--danger)] mx-auto" />
        <h1 className="text-lg font-bold">Kein Zugriff</h1>
        <p className="text-sm text-[var(--text-muted)]">
          Nur für Mitglieder des Kirchenvorstands zugänglich.
        </p>
      </Card>
    );
  }

  const meeting = await store.getCouncilMeetingById(meetingId, user);
  if (!meeting) notFound();

  return <CouncilDetailClient meeting={meeting} />;
}
