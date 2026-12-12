import { notFound, redirect } from "next/navigation";
import { GroupDetailClient } from "@/components/groups/GroupDetailClient";
import { getParishStore } from "@/lib/data";

export const dynamic = "force-dynamic";

export default async function GroupDetailPage({
  params,
}: {
  params: Promise<{ id: string }>;
}) {
  const { id } = await params;
  const groupId = Number(id);
  if (Number.isNaN(groupId)) notFound();

  const store = getParishStore();
  const user = await store.getCurrentUser();
  if (!user) redirect("/login");

  const group = await store.getGroupById(groupId);
  if (!group) notFound();

  const [allEvents, allWiki, channels] = await Promise.all([
    store.getCalendarEventsForUser(user),
    store.getAccessibleWikiPages(user),
    store.getChatChannelsForUser(user),
  ]);

  const groupEvents = allEvents.filter((e) => e.groupId === groupId);
  const groupWikis = allWiki.filter((w) => w.groupId === groupId);
  const groupChannel = channels.find((c) => c.channel.groupId === groupId)?.channel ?? null;

  return (
    <GroupDetailClient
      user={user}
      group={group}
      events={groupEvents}
      wikis={groupWikis}
      chatChannelId={groupChannel?.id ?? null}
    />
  );
}
