import { redirect } from "next/navigation";
import { ChatClient } from "@/components/chat/ChatClient";
import { getParishStore } from "@/lib/data";
import { isSupabaseConfigured } from "@/lib/supabase/config";

export const dynamic = "force-dynamic";

export default async function ChatPage({
  searchParams,
}: {
  searchParams: Promise<{ channel?: string }>;
}) {
  const store = getParishStore();
  const user = await store.getCurrentUser();
  if (!user) redirect("/login");

  const sp = await searchParams;
  const [channels, members] = await Promise.all([
    store.getChatChannelsForUser(user),
    store.getApprovedProfiles(),
  ]);

  const requestedId = sp.channel ? Number(sp.channel) : NaN;
  const activeChannel =
    channels.find((c) => c.channel.id === requestedId)?.channel ??
    channels[0]?.channel ??
    null;

  const initialMessages = activeChannel
    ? await store.getChatMessages(activeChannel.id, user)
    : [];

  if (activeChannel) {
    await store.markChannelRead(activeChannel.id, user);
  }

  return (
    <ChatClient
      user={user}
      channels={channels}
      activeChannelId={activeChannel?.id ?? null}
      initialMessages={initialMessages}
      members={members}
      realtimeEnabled={isSupabaseConfigured()}
    />
  );
}
