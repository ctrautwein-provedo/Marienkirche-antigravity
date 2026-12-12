import { redirect } from "next/navigation";
import { GroupsClient } from "@/components/groups/GroupsClient";
import { getParishStore } from "@/lib/data";

export const dynamic = "force-dynamic";

export default async function GroupsPage() {
  const store = getParishStore();
  const user = await store.getCurrentUser();
  if (!user) redirect("/login");

  const [groups, pages] = await Promise.all([
    store.getAllGroups(),
    store.getAccessibleWikiPages(user),
  ]);

  const buffetPages = pages.filter((p) => p.enableBuffetList);

  return <GroupsClient user={user} groups={groups} buffetPages={buffetPages} />;
}
