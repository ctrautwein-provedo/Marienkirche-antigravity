"use client";

import {
  AlertCircle,
  Columns3,
  List,
  Lock,
  Plus,
  Settings,
  Wrench,
} from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useMemo, useState } from "react";
import {
  createTicketAction,
  updateTicketSettingsAction,
} from "@/app/actions/portal";
import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Card } from "@/components/ui/Card";
import { FilterBar, SegmentedControl } from "@/components/ui/FilterBar";
import { FieldLabel, Input, Select, Textarea } from "@/components/ui/FormControls";
import { Modal } from "@/components/ui/Modal";
import { PageHeader } from "@/components/ui/PageHeader";
import {
  CurrentUserContext,
  ParishGroupWithMembers,
  SupportTicket,
  TicketPriority,
  TicketSettings,
  TicketStatus,
  TicketType,
  UserProfile,
} from "@/lib/types";

const STATUS_LABEL: Record<TicketStatus, string> = {
  Open: "Neu / Offen",
  Accepted: "Angenommen",
  InProgress: "In Bearbeitung",
  Waiting: "Rückfrage",
  Closed: "Erledigt",
  Rejected: "Abgelehnt",
};

const TYPE_LABEL: Record<TicketType, string> = {
  Task: "Aufgabe",
  Maintenance: "Instandhaltung",
  Idea: "Idee",
  Bug: "Fehler",
};

export function TicketsClient({
  user,
  tickets,
  members,
  groups,
  settings,
  openCreateOnLoad,
}: {
  user: CurrentUserContext;
  tickets: SupportTicket[];
  members: UserProfile[];
  groups: ParishGroupWithMembers[];
  settings: TicketSettings;
  openCreateOnLoad: boolean;
}) {
  const router = useRouter();
  const [view, setView] = useState<"list" | "board">("list");
  const [scopeFilter, setScopeFilter] = useState<"all" | "assigned" | "mine" | "unassigned">("all");
  const [typeFilter, setTypeFilter] = useState<string>("all");
  const [createOpen, setCreateOpen] = useState(openCreateOnLoad);
  const [settingsOpen, setSettingsOpen] = useState(false);

  // Create Form
  const [title, setTitle] = useState("");
  const [description, setDescription] = useState("");
  const [type, setType] = useState<TicketType>("Task");
  const [priority, setPriority] = useState<TicketPriority>("Medium");
  const [affectedArea, setAffectedArea] = useState("");
  const [assignedUserId, setAssignedUserId] = useState("");
  const [assignedGroupId, setAssignedGroupId] = useState("");
  const [dueDate, setDueDate] = useState("");
  const [isPrivate, setIsPrivate] = useState(false);

  // Admin Settings
  const [defMaintUser, setDefMaintUser] = useState(
    settings.defaultMaintenanceUserId ?? ""
  );
  const [defMaintGroup, setDefMaintGroup] = useState(
    settings.defaultMaintenanceGroupId ? String(settings.defaultMaintenanceGroupId) : ""
  );

  const myGroupIds = useMemo(
    () =>
      new Set(
        groups
          .filter((g) =>
            g.memberships.some((m) => m.userId === user.userId && m.status === "Active")
          )
          .map((g) => g.id)
      ),
    [groups, user.userId]
  );

  const nowIso = new Date().toISOString();
  const active = tickets.filter((t) => t.status !== "Closed" && t.status !== "Rejected");
  const overdue = active.filter((t) => t.dueDate && t.dueDate < nowIso);
  const unassigned = active.filter(
    (t) => !t.assignedToUserId && !t.assignedToGroupId
  );
  const closed = tickets.filter((t) => t.status === "Closed");

  const filtered = useMemo(() => {
    return tickets.filter((t) => {
      if (typeFilter !== "all" && t.type !== typeFilter) return false;
      if (
        scopeFilter === "assigned" &&
        t.assignedToUserId !== user.userId &&
        (!t.assignedToGroupId || !myGroupIds.has(t.assignedToGroupId))
      ) {
        return false;
      }
      if (scopeFilter === "mine" && t.createdByUserId !== user.userId) return false;
      if (
        scopeFilter === "unassigned" &&
        (t.assignedToUserId || t.assignedToGroupId)
      ) {
        return false;
      }
      return true;
    });
  }, [tickets, typeFilter, scopeFilter, user.userId, myGroupIds]);

  async function handleCreate(e: React.FormEvent) {
    e.preventDefault();
    const res = await createTicketAction({
      title,
      description,
      type,
      priority,
      affectedArea,
      assignedToUserId: assignedUserId || null,
      assignedToGroupId: assignedGroupId ? Number(assignedGroupId) : null,
      dueDate: dueDate ? new Date(dueDate).toISOString() : null,
      isPrivate,
    });
    if (res.ok && res.data) {
      setCreateOpen(false);
      router.push(`/tickets/${res.data}`);
    }
  }

  async function handleSaveSettings(e: React.FormEvent) {
    e.preventDefault();
    await updateTicketSettingsAction({
      defaultMaintenanceUserId: defMaintUser || null,
      defaultMaintenanceGroupId: defMaintGroup ? Number(defMaintGroup) : null,
    });
    setSettingsOpen(false);
    router.refresh();
  }

  return (
    <div className="space-y-6">
      <PageHeader
        overline="Gemeindeleben"
        title="Aufgaben & Tickets"
        subtitle="Instandhaltung, Ideen, Gemeindeaufgaben und Rückmeldungen koordinieren."
        actions={
          <>
            {user.isAdmin && (
              <Button variant="outline" size="md" onClick={() => setSettingsOpen(true)}>
                <Settings className="w-4 h-4" />
                <span>Standard-Zuständigkeit</span>
              </Button>
            )}
            <Button size="md" onClick={() => setCreateOpen(true)}>
              <Plus className="w-4 h-4" />
              <span>Neues Ticket</span>
            </Button>
          </>
        }
      />

      {/* KPI Strip */}
      <div className="grid grid-cols-2 lg:grid-cols-4 gap-3.5">
        <Card padding="sm">
          <div className="text-xs text-[var(--text-muted)] font-semibold">Aktiv</div>
          <div className="text-2xl font-bold mt-1">{active.length}</div>
        </Card>
        <Card padding="sm">
          <div className="text-xs text-[var(--text-muted)] font-semibold">Überfällig</div>
          <div className="text-2xl font-bold mt-1 text-[var(--danger)]">
            {overdue.length}
          </div>
        </Card>
        <Card padding="sm">
          <div className="text-xs text-[var(--text-muted)] font-semibold">Unzugewiesen</div>
          <div className="text-2xl font-bold mt-1 text-[var(--brand-gold-text)]">
            {unassigned.length}
          </div>
        </Card>
        <Card padding="sm">
          <div className="text-xs text-[var(--text-muted)] font-semibold">Erledigt</div>
          <div className="text-2xl font-bold mt-1 text-[var(--success)]">
            {closed.length}
          </div>
        </Card>
      </div>

      {/* Framed Stitch Toolbar */}
      <FilterBar>
        <div className="flex flex-wrap items-center gap-1.5">
          {[
            { key: "all", label: "Alle sichtbaren" },
            { key: "assigned", label: "Mir zugewiesen" },
            { key: "mine", label: "Von mir erstellt" },
            { key: "unassigned", label: "Unzugewiesen" },
          ].map((s) => (
            <button
              key={s.key}
              type="button"
              onClick={() => setScopeFilter(s.key as typeof scopeFilter)}
              className={`px-3 py-1.5 rounded-full text-xs font-semibold border cursor-pointer transition-colors ${
                scopeFilter === s.key
                  ? "bg-[var(--brand-primary)] text-white border-transparent"
                  : "bg-[var(--bg-subtle)] text-[var(--text-muted)] border-[var(--border-soft)] hover:text-[var(--text-main)]"
              }`}
            >
              {s.label}
            </button>
          ))}

          <Select
            value={typeFilter}
            onChange={(e) => setTypeFilter(e.target.value)}
            className="w-auto h-8 px-2.5 text-xs font-semibold"
          >
            <option value="all">Alle Typen</option>
            <option value="Task">Aufgabe</option>
            <option value="Maintenance">Instandhaltung</option>
            <option value="Idea">Idee</option>
            <option value="Bug">Fehler</option>
          </Select>
        </div>

        <SegmentedControl
          value={view}
          onChange={setView}
          options={[
            { value: "list", label: "Liste", icon: <List className="w-3.5 h-3.5" /> },
            { value: "board", label: "Board", icon: <Columns3 className="w-3.5 h-3.5" /> },
          ]}
        />
      </FilterBar>

      {view === "list" ? (
        <div className="space-y-2.5">
          {filtered.map((t) => {
            const isOverdue =
              t.dueDate &&
              t.dueDate < nowIso &&
              t.status !== "Closed" &&
              t.status !== "Rejected";
            return (
              <Link key={t.id} href={`/tickets/${t.id}`} className="block group">
                <Card padding="sm" className="hover:border-[var(--brand-primary)]/50 transition-colors">
                  <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
                    <div className="min-w-0 space-y-1">
                      <div className="flex flex-wrap items-center gap-2">
                        <span className="text-xs font-bold text-[var(--text-muted)]">
                          #{t.id}
                        </span>
                        <span className="text-sm font-bold text-[var(--text-main)] group-hover:text-[var(--brand-primary)]">
                          {t.title}
                        </span>
                        {t.isPrivate && (
                          <Badge variant="accent">
                            <Lock className="w-3 h-3" /> Vertraulich
                          </Badge>
                        )}
                      </div>
                      <div className="text-xs text-[var(--text-muted)] flex flex-wrap gap-x-3 gap-y-1">
                        <span>{TYPE_LABEL[t.type]}</span>
                        <span>Erstellt von {t.createdByDisplayName}</span>
                        {t.assignedToDisplayName && (
                          <span>Zuständig: {t.assignedToDisplayName}</span>
                        )}
                        {t.assignedToGroupName && (
                          <span>Gruppe: {t.assignedToGroupName}</span>
                        )}
                        {t.dueDate && (
                          <span className={isOverdue ? "text-[var(--danger)] font-semibold" : ""}>
                            <AlertCircle className="w-3 h-3 inline mr-0.5" />
                            Fällig: {new Date(t.dueDate).toLocaleDateString("de-DE")}
                          </span>
                        )}
                      </div>
                    </div>

                    <div className="flex items-center gap-2 shrink-0">
                      <Badge
                        variant={
                          t.priority === "High"
                            ? "accent"
                            : t.priority === "Medium"
                            ? "gold"
                            : "primary"
                        }
                      >
                        {t.priority === "High"
                          ? "Hoch"
                          : t.priority === "Medium"
                          ? "Mittel"
                          : "Niedrig"}
                      </Badge>
                      <Badge variant={t.status === "Closed" ? "success" : "neutral"}>
                        {STATUS_LABEL[t.status]}
                      </Badge>
                    </div>
                  </div>
                </Card>
              </Link>
            );
          })}
        </div>
      ) : (
        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-4">
          {(["Open", "InProgress", "Waiting", "Closed"] as TicketStatus[]).map((col) => {
            const colItems = filtered.filter((t) =>
              col === "Open" ? t.status === "Open" || t.status === "Accepted" : t.status === col
            );
            return (
              <Card key={col} padding="sm" className="space-y-3">
                <div className="flex items-center justify-between">
                  <span className="text-xs font-bold uppercase tracking-wider text-[var(--text-muted)]">
                    {STATUS_LABEL[col]}
                  </span>
                  <Badge variant="neutral">{colItems.length}</Badge>
                </div>
                <div className="space-y-2">
                  {colItems.map((t) => (
                    <Link
                      key={t.id}
                      href={`/tickets/${t.id}`}
                      className="block p-3 rounded-xl bg-[var(--bg-canvas)] border border-[var(--border-soft)] hover:border-[var(--brand-primary)] transition-colors"
                    >
                      <div className="text-xs font-bold text-[var(--text-main)]">
                        #{t.id} {t.title}
                      </div>
                      <div className="text-[11px] text-[var(--text-muted)] mt-1">
                        {t.assignedToDisplayName || t.assignedToGroupName || "Unzugewiesen"}
                      </div>
                    </Link>
                  ))}
                </div>
              </Card>
            );
          })}
        </div>
      )}

      {/* Create Ticket Modal */}
      <Modal
        open={createOpen}
        onClose={() => setCreateOpen(false)}
        title="Neues Ticket / Neue Aufgabe"
      >
        <form onSubmit={handleCreate} className="space-y-3.5">
          <div>
            <FieldLabel>Titel *</FieldLabel>
            <Input
              type="text"
              required
              value={title}
              onChange={(e) => setTitle(e.target.value)}
            />
          </div>

          <div className="grid grid-cols-2 gap-3">
            <div>
              <FieldLabel>Typ</FieldLabel>
              <Select
                value={type}
                onChange={(e) => setType(e.target.value as TicketType)}
              >
                <option value="Task">Aufgabe</option>
                <option value="Maintenance">Instandhaltung (Hausmeister)</option>
                <option value="Idea">Idee</option>
                <option value="Bug">Fehler</option>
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
          </div>

          <div>
            <FieldLabel>Beschreibung *</FieldLabel>
            <Textarea
              rows={3}
              required
              value={description}
              onChange={(e) => setDescription(e.target.value)}
            />
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <div>
              <FieldLabel>Zuständige Person (optional)</FieldLabel>
              <Select
                value={assignedUserId}
                onChange={(e) => setAssignedUserId(e.target.value)}
              >
                <option value="">– Offen / Standard –</option>
                {members.map((m) => (
                  <option key={m.id} value={m.id}>
                    {m.displayName}
                  </option>
                ))}
              </Select>
            </div>
            <div>
              <FieldLabel>Zuständige Gruppe (optional)</FieldLabel>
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
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <div>
              <FieldLabel>Ort / Bereich</FieldLabel>
              <Input
                type="text"
                value={affectedArea}
                onChange={(e) => setAffectedArea(e.target.value)}
                placeholder="z. B. Pfarrhaus, Kirche"
              />
            </div>
            <div>
              <FieldLabel>Fällig bis</FieldLabel>
              <Input
                type="date"
                value={dueDate}
                onChange={(e) => setDueDate(e.target.value)}
              />
            </div>
          </div>

          <label className="inline-flex items-center gap-2 text-xs font-semibold cursor-pointer">
            <input
              type="checkbox"
              checked={isPrivate}
              onChange={(e) => setIsPrivate(e.target.checked)}
            />
            <span>Vertraulich (nur für Ersteller, Zuständige &amp; Admins sichtbar)</span>
          </label>

          <div className="flex justify-end gap-2 pt-2 border-t border-[var(--border-soft)]">
            <Button type="button" variant="outline" onClick={() => setCreateOpen(false)}>
              Abbrechen
            </Button>
            <Button type="submit">Ticket erstellen</Button>
          </div>
        </form>
      </Modal>

      {/* Admin Maintenance Settings Modal */}
      <Modal
        open={settingsOpen}
        onClose={() => setSettingsOpen(false)}
        title="Standard-Zuständigkeit für Instandhaltung"
      >
        <form onSubmit={handleSaveSettings} className="space-y-4">
          <p className="text-xs text-[var(--text-muted)] flex items-center gap-2">
            <Wrench className="w-4 h-4 text-[var(--brand-primary)]" />
            <span>
              Neue Instandhaltungsmeldungen ohne explizite Auswahl werden automatisch hier
              zugewiesen.
            </span>
          </p>
          <div>
            <label className="block text-xs font-semibold text-[var(--text-muted)] mb-1">
              Standard-Person
            </label>
            <select
              value={defMaintUser}
              onChange={(e) => setDefMaintUser(e.target.value)}
              className="w-full h-9.5 px-3 rounded-lg bg-[var(--bg-canvas)] border border-[var(--border-soft)] text-sm"
            >
              <option value="">– Keine –</option>
              {members.map((m) => (
                <option key={m.id} value={m.id}>
                  {m.displayName}
                </option>
              ))}
            </select>
          </div>
          <div>
            <label className="block text-xs font-semibold text-[var(--text-muted)] mb-1">
              Standard-Gruppe
            </label>
            <select
              value={defMaintGroup}
              onChange={(e) => setDefMaintGroup(e.target.value)}
              className="w-full h-9.5 px-3 rounded-lg bg-[var(--bg-canvas)] border border-[var(--border-soft)] text-sm"
            >
              <option value="">– Keine –</option>
              {groups.map((g) => (
                <option key={g.id} value={g.id}>
                  {g.name}
                </option>
              ))}
            </select>
          </div>
          <div className="flex justify-end gap-2">
            <Button type="button" variant="outline" onClick={() => setSettingsOpen(false)}>
              Abbrechen
            </Button>
            <Button type="submit">Speichern</Button>
          </div>
        </form>
      </Modal>
    </div>
  );
}
