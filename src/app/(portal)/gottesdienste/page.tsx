import { redirect } from "next/navigation";
import { WorshipClient } from "@/components/worship/WorshipClient";
import { getParishStore } from "@/lib/data";

export const dynamic = "force-dynamic";

export default async function WorshipPage() {
  const store = getParishStore();
  const user = await store.getCurrentUser();
  if (!user) redirect("/login");

  const [services, users, groups] = await Promise.all([
    store.getWorshipServices(),
    store.getApprovedProfiles(),
    store.getAllGroups(),
  ]);

  return (
    <WorshipClient
      user={user}
      services={services}
      users={users}
      groups={groups}
    />
  );
}
