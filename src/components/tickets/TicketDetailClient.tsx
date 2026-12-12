"use client";

import {
  CheckSquare,
  Lock,
  MessageSquare,
  Plus,
  Send,
  Square,
  Trash2,
} from "lucide-react";
import { useRouter } from "next/navigation";
import { useState } from "react";
import {
  addTicketChecklistItemAction,
  addTicketCommentAction,
  deleteTicketChecklistItemAction,
  toggleTicketChecklistItemAction,
  updateTicketAction,
} from "@/app/actions/portal";
import { Avatar } from "@/components/ui/Avatar";
import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Card } from "@/components/ui/Card";
import { FieldLabel, Input, Select } from "@/components/ui/FormControls";
import { PageHeader } from "@/components/ui/PageHeader";
import { formatIsoTimestamp } from "@/lib/format";
import {
  CurrentUserContext,
  ParishGroupWithMembers,
  SupportTicket,
  TicketPriority,
  TicketStatus,
  UserProfile,
} from "@/lib/types";

export function TicketDetailClient({
  ticket,
  members,
  groups,
}: {
  user: CurrentUserContext;
  ticket: SupportTicket;
  members: UserProfile[];
  groups: ParishGroupWithMembers[];
}) {
  const router = useRouter();
  const [status, setStatus] = useState<TicketStatus>(ticket.status);
  const [priority, setPriority] = useState<TicketPriority>(ticket.priority);
  const [assignedUserId, setAssignedUserId] = useState(ticket.assignedToUserId ?? "");
  const [assignedGroupId, setAssignedGroupId] = useState(
    ticket.assignedToGroupId ? String(ticket.assignedToGroupId) : ""
  );
  const [newCheckTitle, setNewCheckTitle] = useState("");
  const [commentText, setCommentText] = useState("");
  const [saving, setSaving] = useState(false);

  async function handleUpdateMeta() {
    setSaving(true);
    await updateTicketAction(ticket.id, {
      status,
      priority,
      assignedToUserId: assignedUserId || null,
      assignedToGroupId: assignedGroupId ? Number(assignedGroupId) : null,
    });
    setSaving(false);
    router.refresh();
  }

  async function handleAddCheck(e: React.FormEvent) {
    e.preventDefault();
    if (!newCheckTitle.trim()) return;
    await addTicketChecklistItemAction(ticket.id, newCheckTitle);
    setNewCheckTitle("");
    router.refresh();
  }

  async function handleAddComment(e: React.FormEvent) {
    e.preventDefault();
    if (!commentText.trim()) return;
    await addTicketCommentAction(ticket.id, commentText, null);
    setCommentText("");
    router.refresh();
  }

  return (
    <div className="space-y-6">
      <PageHeader
        backHref="/tickets"
        backLabel="Alle Aufgaben & Tickets"
        overline={`Aufgabe #${ticket.id} · ${ticket.type}`}
        title={ticket.title}
        subtitle={`Erstellt von ${ticket.createdByDisplayName} am ${formatIsoTimestamp(ticket.createdAt)}`}
        actions={
          ticket.isPrivate ? (
            <Badge variant="accent">
              <Lock className="w-3 h-3" /> Vertraulich
            </Badge>
          ) : undefined
        }
      />

      <div className="grid grid-cols-1 lg:grid-cols-12 gap-6">
        <div className="lg:col-span-8 space-y-5">
          <Card>
            <div className="text-sm whitespace-pre-wrap leading-relaxed text-[var(--text-main)]">
              {ticket.description}
            </div>
          </Card>

          {/* Checklist */}
          <Card>
            <h2 className="text-base font-bold mb-3">Checkliste</h2>
            <div className="space-y-2 mb-3">
              {ticket.checklistItems.length === 0 ? (
                <p className="text-xs text-[var(--text-muted)]">
                  Noch keine Arbeitsschritte eingetragen.
                </p>
              ) : (
                ticket.checklistItems.map((item) => (
                  <div
                    key={item.id}
                    className="flex items-center justify-between gap-2 px-3 py-2 rounded-lg border border-[var(--border-soft)]"
                  >
                    <button
                      type="button"
                      onClick={async () => {
                        await toggleTicketChecklistItemAction(ticket.id, item.id);
                        router.refresh();
                      }}
                      className="flex items-center gap-2.5 text-left text-sm cursor-pointer"
                    >
                      {item.isDone ? (
                        <CheckSquare className="w-4 h-4 text-[var(--success)]" />
                      ) : (
                        <Square className="w-4 h-4 text-[var(--text-muted)]" />
                      )}
                      <span className={item.isDone ? "line-through text-[var(--text-muted)]" : ""}>
                        {item.title}
                      </span>
                    </button>
                    <button
                      type="button"
                      onClick={async () => {
                        await deleteTicketChecklistItemAction(ticket.id, item.id);
                        router.refresh();
                      }}
                      className="text-[var(--text-muted)] hover:text-[var(--danger)] cursor-pointer"
                    >
                      <Trash2 className="w-3.5 h-3.5" />
                    </button>
                  </div>
                ))
              )}
            </div>
            <form onSubmit={handleAddCheck} className="flex gap-2">
              <Input
                type="text"
                value={newCheckTitle}
                onChange={(e) => setNewCheckTitle(e.target.value)}
                placeholder="Neuer Checklistenpunkt…"
                className="flex-1 h-9 text-xs"
              />
              <Button type="submit" size="sm" variant="outline">
                <Plus className="w-3.5 h-3.5" /> Hinzufügen
              </Button>
            </form>
          </Card>

          {/* Comments */}
          <Card>
            <h2 className="text-base font-bold mb-3 flex items-center gap-2">
              <MessageSquare className="w-4 h-4 text-[var(--brand-primary)]" />
              <span>Kommentare ({ticket.comments.length})</span>
            </h2>

            <div className="space-y-3 mb-4">
              {ticket.comments.map((c) => (
                <div key={c.id} className="flex items-start gap-3">
                  <Avatar name={c.authorDisplayName} size="sm" />
                  <div className="flex-1 p-3 rounded-xl bg-[var(--bg-subtle)]/50 border border-[var(--border-soft)]">
                    <div className="flex items-center justify-between gap-2 text-xs">
                      <span className="font-bold">{c.authorDisplayName}</span>
                      <span className="text-[var(--text-muted)]">
                        {formatIsoTimestamp(c.createdAt)}
                      </span>
                    </div>
                    <p className="text-sm mt-1 whitespace-pre-wrap">{c.content}</p>
                  </div>
                </div>
              ))}
            </div>

            <form onSubmit={handleAddComment} className="flex gap-2">
              <Input
                type="text"
                value={commentText}
                onChange={(e) => setCommentText(e.target.value)}
                placeholder="Kommentar schreiben…"
                className="flex-1"
              />
              <Button type="submit" size="md">
                <Send className="w-3.5 h-3.5" /> Senden
              </Button>
            </form>
          </Card>
        </div>

        {/* Right Sidebar: Controls */}
        <div className="lg:col-span-4 space-y-4">
          <Card className="space-y-3.5">
            <h2 className="text-sm font-bold">Status &amp; Zuständigkeit</h2>

            <div>
              <FieldLabel>Status</FieldLabel>
              <Select
                value={status}
                onChange={(e) => setStatus(e.target.value as TicketStatus)}
              >
                <option value="Open">Neu / Offen</option>
                <option value="Accepted">Angenommen</option>
                <option value="InProgress">In Bearbeitung</option>
                <option value="Waiting">Rückfrage</option>
                <option value="Closed">Erledigt</option>
                <option value="Rejected">Abgelehnt</option>
              </Select>
            </div>

            <div>
              <FieldLabel>Priorität</FieldLabel>
              <Select
                value={priority}
                onChange={(e) => setPriority(e.target.value as TicketPriority)}
              >
                <option value="Low">Niedrig</option>
                <option value="Medium">Mittel</option>
                <option value="High">Hoch</option>
              </Select>
            </div>

            <div>
              <FieldLabel>Zugewiesen an Person</FieldLabel>
              <Select
                value={assignedUserId}
                onChange={(e) => setAssignedUserId(e.target.value)}
              >
                <option value="">– Offen –</option>
                {members.map((m) => (
                  <option key={m.id} value={m.id}>
                    {m.displayName}
                  </option>
                ))}
              </Select>
            </div>

            <div>
              <FieldLabel>Zugewiesen an Gruppe</FieldLabel>
              <Select
                value={assignedGroupId}
                onChange={(e) => setAssignedGroupId(e.target.value)}
              >
                <option value="">– Keine –</option>
                {groups.map((g) => (
                  <option key={g.id} value={g.id}>
                    {g.name}
                  </option>
                ))}
              </Select>
            </div>

            <Button onClick={handleUpdateMeta} disabled={saving} className="w-full">
              {saving ? "Speichert…" : "Änderungen übernehmen"}
            </Button>
          </Card>
        </div>
      </div>
    </div>
  );
}
