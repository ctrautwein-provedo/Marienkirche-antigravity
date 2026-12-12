import { redirect } from "next/navigation";
import { MembersClient } from "@/components/members/MembersClient";
import { getParishStore } from "@/lib/data";

export const dynamic = "force-dynamic";

export default async function MembersPage({
  searchParams,
}: {
  searchParams: Promise<{ q?: string }>;
}) {
  const store = getParishStore();
  const user = await store.getCurrentUser();
  if (!user) redirect("/login");

  const [profiles, groups] = await Promise.all([
    store.getApprovedProfiles(),
    store.getAllGroups(),
  ]);
  const sp = await searchParams;

  return (
    <MembersClient
      user={user}
      profiles={profiles}
      groups={groups}
      initialQuery={sp.q ?? ""}
    />
  );
}
