"use client";

import {
  Hash,
  MessageSquarePlus,
  Reply,
  Search,
  Send,
  Users,
  X,
} from "lucide-react";
import { useRouter } from "next/navigation";
import { useEffect, useMemo, useState } from "react";
import {
  sendChatMessageAction,
  startDirectMessageAction,
} from "@/app/actions/portal";
import { Avatar } from "@/components/ui/Avatar";
import { Button } from "@/components/ui/Button";
import { Input } from "@/components/ui/FormControls";
import { IconTile } from "@/components/ui/IconTile";
import { Modal } from "@/components/ui/Modal";
import { PageHeader } from "@/components/ui/PageHeader";
import { formatTimeOnly } from "@/lib/format";
import { createSupabaseBrowserClient } from "@/lib/supabase/client";
import {
  ChatChannelSummary,
  ChatMessage,
  CurrentUserContext,
  UserProfile,
} from "@/lib/types";

export function ChatClient({
  user,
  channels,
  activeChannelId,
  initialMessages,
  members,
  realtimeEnabled,
}: {
  user: CurrentUserContext;
  channels: ChatChannelSummary[];
  activeChannelId: number | null;
  initialMessages: ChatMessage[];
  members: UserProfile[];
  realtimeEnabled: boolean;
}) {
  const router = useRouter();
  const [filter, setFilter] = useState("");
  const [draft, setDraft] = useState("");
  const [replyTo, setReplyTo] = useState<ChatMessage | null>(null);
  const [sending, setSending] = useState(false);
  const [dmModalOpen, setDmModalOpen] = useState(false);

  const activeSummary = channels.find((c) => c.channel.id === activeChannelId);

  useEffect(() => {
    if (!realtimeEnabled || !activeChannelId) return;
    const sb = createSupabaseBrowserClient();
    const sub = sb
      .channel(`chat-${activeChannelId}`)
      .on(
        "postgres_changes",
        {
          event: "INSERT",
          schema: "public",
          table: "chat_messages",
          filter: `channel_id=eq.${activeChannelId}`,
        },
        () => {
          router.refresh();
        }
      )
      .subscribe();
    return () => {
      sb.removeChannel(sub);
    };
  }, [realtimeEnabled, activeChannelId, router]);

  const grouped = useMemo(() => {
    const q = filter.trim().toLowerCase();
    const list = q
      ? channels.filter((c) => c.displayTitle.toLowerCase().includes(q))
      : channels;

    return {
      publicChannels: list.filter(
        (c) => !c.channel.isDirectMessage && !c.channel.groupId
      ),
      groupChannels: list.filter(
        (c) => !c.channel.isDirectMessage && Boolean(c.channel.groupId)
      ),
      dmChannels: list.filter((c) => c.channel.isDirectMessage),
    };
  }, [channels, filter]);

  async function handleSend(e: React.FormEvent) {
    e.preventDefault();
    if (!activeChannelId || !draft.trim() || sending) return;
    setSending(true);
    const res = await sendChatMessageAction(
      activeChannelId,
      draft,
      replyTo?.id ?? null
    );
    setSending(false);
    if (res.ok) {
      setDraft("");
      setReplyTo(null);
      router.refresh();
    }
  }

  async function handleStartDm(partnerId: string) {
    const res = await startDirectMessageAction(partnerId);
    setDmModalOpen(false);
    if (res.ok && res.data) {
      router.push(`/chat?channel=${res.data}`);
    }
  }

  return (
    <div className="space-y-6">
      <PageHeader
        overline="Gemeindeleben"
        title="Austausch & Chat"
        subtitle="Kanäle, Gruppen-Chats und geschützte Direktnachrichten in der Gemeinde."
        actions={
          <Button size="md" onClick={() => setDmModalOpen(true)}>
            <MessageSquarePlus className="w-4 h-4" />
            <span>Direktnachricht</span>
          </Button>
        }
      />

      {/* Framed Stitch Split Shell */}
      <div className="rounded-[14px] border border-[var(--border-soft)] bg-[var(--bg-surface)] overflow-hidden grid grid-cols-1 lg:grid-cols-12 min-h-[68vh]">
        {/* Left Pane: Channels (Container Low) */}
        <aside className="lg:col-span-4 xl:col-span-3 bg-[var(--bg-subtle)]/75 border-b lg:border-b-0 lg:border-r border-[var(--border-soft)] p-3.5 flex flex-col gap-3">
          <div className="relative">
            <Search className="w-3.5 h-3.5 text-[var(--text-muted)] absolute left-3 top-1/2 -translate-y-1/2" />
            <Input
              type="text"
              value={filter}
              onChange={(e) => setFilter(e.target.value)}
              placeholder="Kanäle & Personen filtern…"
              className="pl-8 h-9 text-xs"
            />
          </div>

          <div className="space-y-4 overflow-y-auto max-h-[54vh] pr-0.5">
            {grouped.publicChannels.length > 0 && (
              <div>
                <div className="text-[11px] font-bold uppercase tracking-[0.07em] text-[var(--text-muted)] px-2 mb-1.5">
                  Öffentliche Kanäle
                </div>
                <div className="space-y-1">
                  {grouped.publicChannels.map((item) => (
                    <ChannelRow
                      key={item.channel.id}
                      item={item}
                      active={item.channel.id === activeChannelId}
                      icon={<Hash className="w-3.5 h-3.5" />}
                      onSelect={() => router.push(`/chat?channel=${item.channel.id}`)}
                    />
                  ))}
                </div>
              </div>
            )}

            {grouped.groupChannels.length > 0 && (
              <div>
                <div className="text-[11px] font-bold uppercase tracking-[0.07em] text-[var(--text-muted)] px-2 mb-1.5">
                  Meine Gruppen
                </div>
                <div className="space-y-1">
                  {grouped.groupChannels.map((item) => (
                    <ChannelRow
                      key={item.channel.id}
                      item={item}
                      active={item.channel.id === activeChannelId}
                      icon={<Users className="w-3.5 h-3.5" />}
                      onSelect={() => router.push(`/chat?channel=${item.channel.id}`)}
                    />
                  ))}
                </div>
              </div>
            )}

            {grouped.dmChannels.length > 0 && (
              <div>
                <div className="text-[11px] font-bold uppercase tracking-[0.07em] text-[var(--text-muted)] px-2 mb-1.5">
                  Direktnachrichten
                </div>
                <div className="space-y-1">
                  {grouped.dmChannels.map((item) => (
                    <ChannelRow
                      key={item.channel.id}
                      item={item}
                      active={item.channel.id === activeChannelId}
                      icon={
                        <span className="w-2 h-2 rounded-full bg-[var(--brand-primary)]" />
                      }
                      onSelect={() => router.push(`/chat?channel=${item.channel.id}`)}
                    />
                  ))}
                </div>
              </div>
            )}
          </div>
        </aside>

        {/* Right Pane: Conversation */}
        <section className="lg:col-span-8 xl:col-span-9 flex flex-col">
          {activeSummary ? (
            <>
              <div className="px-5 py-3.5 border-b border-[var(--border-soft)] flex items-center justify-between gap-3 bg-[var(--bg-surface)]">
                <div className="min-w-0">
                  <h2 className="text-base font-bold text-[var(--text-main)] truncate">
                    {activeSummary.displayTitle}
                  </h2>
                  {activeSummary.channel.topic && (
                    <p className="text-xs text-[var(--text-muted)] truncate">
                      {activeSummary.channel.topic}
                    </p>
                  )}
                </div>
              </div>

              <div className="flex-1 p-5 space-y-4 overflow-y-auto max-h-[52vh]">
                {initialMessages.length === 0 ? (
                  <div className="py-12 text-center text-sm text-[var(--text-muted)]">
                    Noch keine Nachrichten in diesem Kanal. Schreiben Sie die erste Nachricht!
                  </div>
                ) : (
                  initialMessages.map((m) => {
                    const isOwn = m.senderUserId === user.userId;
                    return (
                      <div
                        key={m.id}
                        className={`flex items-start gap-3 group ${
                          isOwn ? "flex-row-reverse" : ""
                        }`}
                      >
                        <Avatar
                          name={m.senderDisplayName}
                          size="md"
                          tone={isOwn ? "primary" : "subtle"}
                        />
                        <div
                          className={`max-w-[78%] flex flex-col ${
                            isOwn ? "items-end" : "items-start"
                          }`}
                        >
                          <div
                            className={`flex items-center gap-2 mb-1 ${
                              isOwn ? "flex-row-reverse" : ""
                            }`}
                          >
                            <span className="text-xs font-bold text-[var(--text-main)]">
                              {m.senderDisplayName}
                            </span>
                            <span className="text-[11px] text-[var(--text-muted)]">
                              {formatTimeOnly(m.sentAt)} Uhr
                            </span>
                            <button
                              type="button"
                              onClick={() => setReplyTo(m)}
                              className="opacity-0 group-hover:opacity-100 text-xs text-[var(--text-muted)] hover:text-[var(--brand-primary-text)] inline-flex items-center gap-1 cursor-pointer transition-opacity"
                            >
                              <Reply className="w-3 h-3" />
                              <span>Antworten</span>
                            </button>
                          </div>

                          <div
                            className={`rounded-2xl px-4 py-2.5 text-sm leading-relaxed whitespace-pre-wrap ${
                              isOwn
                                ? "bg-[var(--brand-primary)] text-white rounded-tr-sm"
                                : "bg-[var(--bg-subtle)] text-[var(--text-main)] border border-[var(--border-soft)] rounded-tl-sm"
                            }`}
                          >
                            {m.replyToSnippet && (
                              <div
                                className={`mb-2 px-3 py-1.5 rounded-lg border-l-2 text-xs ${
                                  isOwn
                                    ? "bg-white/12 border-white/60 text-white/90"
                                    : "bg-[var(--bg-surface)] border-[var(--brand-primary)] text-[var(--text-muted)]"
                                }`}
                              >
                                <div className="font-semibold">
                                  Antwort an {m.replyToSenderName}
                                </div>
                                <div className="truncate">{m.replyToSnippet}</div>
                              </div>
                            )}
                            {m.content}
                          </div>
                        </div>
                      </div>
                    );
                  })
                )}
              </div>

              <form
                onSubmit={handleSend}
                className="p-3.5 border-t border-[var(--border-soft)] bg-[var(--bg-subtle)]/40 space-y-2"
              >
                {replyTo && (
                  <div className="flex items-center justify-between px-3 py-1.5 rounded-lg bg-[var(--bg-subtle)] text-xs">
                    <span className="truncate text-[var(--text-muted)]">
                      Antwort an <strong>{replyTo.senderDisplayName}</strong>:{" "}
                      {replyTo.content.slice(0, 60)}
                    </span>
                    <button
                      type="button"
                      onClick={() => setReplyTo(null)}
                      className="text-[var(--text-muted)] hover:text-[var(--text-main)] cursor-pointer"
                    >
                      <X className="w-3.5 h-3.5" />
                    </button>
                  </div>
                )}
                <div className="flex items-center gap-2">
                  <Input
                    type="text"
                    value={draft}
                    onChange={(e) => setDraft(e.target.value)}
                    placeholder={`Nachricht an ${activeSummary.displayTitle} schreiben…`}
                    className="flex-1 h-10"
                  />
                  <Button type="submit" disabled={sending || !draft.trim()}>
                    <span>Senden</span>
                    <Send className="w-3.5 h-3.5" />
                  </Button>
                </div>
              </form>
            </>
          ) : (
            <div className="p-10 text-center text-sm text-[var(--text-muted)]">
              Kein Kanal ausgewählt.
            </div>
          )}
        </section>
      </div>

      <Modal
        open={dmModalOpen}
        onClose={() => setDmModalOpen(false)}
        title="Neue Direktnachricht"
      >
        <div className="space-y-1.5 max-h-80 overflow-y-auto">
          {members
            .filter((m) => m.id !== user.userId)
            .map((m) => (
              <button
                key={m.id}
                type="button"
                onClick={() => handleStartDm(m.id)}
                className="w-full flex items-center gap-3 p-2.5 rounded-xl hover:bg-[var(--bg-subtle)] text-left cursor-pointer"
              >
                <Avatar name={m.displayName} size="sm" />
                <div>
                  <div className="text-sm font-semibold">{m.displayName}</div>
                  <div className="text-xs text-[var(--text-muted)]">{m.email}</div>
                </div>
              </button>
            ))}
        </div>
      </Modal>
    </div>
  );
}

function ChannelRow({
  item,
  active,
  icon,
  onSelect,
}: {
  item: ChatChannelSummary;
  active: boolean;
  icon: React.ReactNode;
  onSelect: () => void;
}) {
  return (
    <button
      type="button"
      onClick={onSelect}
      className={`w-full flex items-center justify-between gap-2 px-2.5 py-2 rounded-[10px] text-left text-xs font-semibold transition-colors cursor-pointer ${
        active
          ? "bg-[var(--bg-surface)] text-[var(--text-main)] shadow-xs border border-[var(--border-soft)]"
          : "text-[var(--text-muted)] hover:text-[var(--text-main)] hover:bg-[var(--bg-surface)]/60"
      }`}
    >
      <span className="flex items-center gap-2.5 min-w-0">
        <IconTile
          size="sm"
          tone={active ? "primary" : "neutral"}
          className="w-7 h-7 rounded-lg"
        >
          {icon}
        </IconTile>
        <span className="truncate">{item.displayTitle}</span>
      </span>
      {item.unreadCount > 0 && (
        <span className="inline-flex items-center justify-center min-w-[18px] h-[18px] px-1 rounded-full text-[10px] font-bold bg-[var(--brand-primary)] text-white">
          {item.unreadCount}
        </span>
      )}
    </button>
  );
}
