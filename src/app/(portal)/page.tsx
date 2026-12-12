import { redirect } from "next/navigation";
import { DashboardClient } from "@/components/dashboard/DashboardClient";
import { getParishStore } from "@/lib/data";

export const dynamic = "force-dynamic";

export default async function DashboardPage() {
  const store = getParishStore();
  const user = await store.getCurrentUser();
  if (!user) redirect("/login");

  const snapshot = await store.getDashboardSnapshot(user);

  return <DashboardClient user={user} snapshot={snapshot} />;
}
