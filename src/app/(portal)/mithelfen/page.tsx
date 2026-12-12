import { redirect } from "next/navigation";
import { WikiListClient } from "@/components/wiki/WikiListClient";
import { getParishStore } from "@/lib/data";

export const dynamic = "force-dynamic";

export default async function MithelfenPage() {
  const store = getParishStore();
  const user = await store.getCurrentUser();
  if (!user) redirect("/login");

  const [pages, groups] = await Promise.all([
    store.getAccessibleWikiPages(user),
    store.getAllGroups(),
  ]);

  const myGroups = groups.filter(
    (g) =>
      user.isAdmin ||
      g.memberships.some((m) => m.userId === user.userId && m.status === "Active")
  );

  return (
    <WikiListClient
      user={user}
      pages={pages}
      myGroups={myGroups}
      mode="mithelfen"
      initialTab="all"
    />
  );
}
