"use client";

import {
  CheckCircle2,
  Edit3,
  History,
  Lock,
  Plus,
  Trash2,
  Utensils,
} from "lucide-react";
import { useRouter } from "next/navigation";
import { useState } from "react";
import {
  addBuffetItemAction,
  claimBuffetItemAction,
  deleteBuffetItemAction,
  saveWikiPageAction,
  unclaimBuffetItemAction,
} from "@/app/actions/portal";
import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Card } from "@/components/ui/Card";
import { FieldLabel, Input, Textarea } from "@/components/ui/FormControls";
import { MarkdownView } from "@/components/ui/MarkdownView";
import { PageHeader } from "@/components/ui/PageHeader";
import { formatIsoTimestamp } from "@/lib/format";
import { CurrentUserContext, WikiPage } from "@/lib/types";

export function WikiDetailClient({
  user,
  page,
}: {
  user: CurrentUserContext;
  page: WikiPage;
}) {
  const router = useRouter();
  const [editing, setEditing] = useState(false);
  const [showHistory, setShowHistory] = useState(false);

  const [title, setTitle] = useState(page.title);
  const [category, setCategory] = useState(page.category);
  const [markdown, setMarkdown] = useState(page.markdownContent);
  const [enableBuffet, setEnableBuffet] = useState(page.enableBuffetList);
  const [buffetTitle, setBuffetTitle] = useState(page.buffetTitle ?? "Mitbringliste");
  const [revSummary, setRevSummary] = useState("");

  // Buffet Add & Claim
  const [newItemName, setNewItemName] = useState("");
  const [newItemNote, setNewItemNote] = useState("");
  const [claimNotes, setClaimNotes] = useState<Record<number, string>>({});
  const [feedback, setFeedback] = useState<string | null>(null);

  const openCount = page.buffetItems.filter((b) => !b.claimedByUserId).length;
  const totalCount = page.buffetItems.length;
  const pct =
    totalCount > 0 ? Math.round(((totalCount - openCount) / totalCount) * 100) : 0;

  async function handleSavePage(e: React.FormEvent) {
    e.preventDefault();
    const res = await saveWikiPageAction({
      id: page.id,
      title,
      category,
      markdownContent: markdown,
      groupId: page.groupId,
      isKirchenvorstandOnly: page.isKirchenvorstandOnly,
      enableBuffetList: enableBuffet,
      buffetTitle,
      revisionSummary: revSummary || "Bearbeitet",
    });
    if (!res.ok) {
      setFeedback(res.error);
      return;
    }
    setEditing(false);
    setRevSummary("");
    router.refresh();
  }

  async function handleAddBuffet(e: React.FormEvent) {
    e.preventDefault();
    if (!newItemName.trim()) return;
    await addBuffetItemAction(page.id, page.slug, newItemName, newItemNote || null);
    setNewItemName("");
    setNewItemNote("");
    router.refresh();
  }

  return (
    <div className="space-y-6">
      <PageHeader
        backHref={page.enableBuffetList ? "/mithelfen" : "/wiki"}
        backLabel={page.enableBuffetList ? "Zurück zu Mithelfen" : "Zurück zum Wiki"}
        overline={page.category}
        title={page.title}
        subtitle={`Zuletzt aktualisiert: ${formatIsoTimestamp(page.updatedAt)}${
          page.updatedByDisplayName ? ` von ${page.updatedByDisplayName}` : ""
        }`}
        actions={
          <>
            <Button
              variant="outline"
              size="sm"
              onClick={() => setShowHistory((v) => !v)}
            >
              <History className="w-3.5 h-3.5" />
              <span>Verlauf ({page.revisions?.length ?? 0})</span>
            </Button>
            <Button
              variant={editing ? "outline" : "primary"}
              size="sm"
              onClick={() => setEditing((v) => !v)}
            >
              <Edit3 className="w-3.5 h-3.5" />
              <span>{editing ? "Abbrechen" : "Bearbeiten"}</span>
            </Button>
          </>
        }
      />

      {feedback && (
        <div className="px-4 py-3 rounded-[14px] bg-[var(--danger-soft)] text-[var(--danger)] text-sm">
          {feedback}
        </div>
      )}

      {/* Main Content or Editor */}
      <Card>
        {editing ? (
          <form onSubmit={handleSavePage} className="space-y-4">
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <div>
                <FieldLabel>Titel</FieldLabel>
                <Input
                  type="text"
                  required
                  value={title}
                  onChange={(e) => setTitle(e.target.value)}
                />
              </div>
              <div>
                <FieldLabel>Kategorie</FieldLabel>
                <Input
                  type="text"
                  value={category}
                  onChange={(e) => setCategory(e.target.value)}
                />
              </div>
            </div>

            <div className="flex flex-wrap items-center gap-3">
              <label className="inline-flex items-center gap-2 text-xs font-semibold cursor-pointer">
                <input
                  type="checkbox"
                  checked={enableBuffet}
                  onChange={(e) => setEnableBuffet(e.target.checked)}
                  className="accent-[var(--brand-primary)]"
                />
                <span>Mithelfen-Liste aktivieren</span>
              </label>
              {enableBuffet && (
                <Input
                  type="text"
                  value={buffetTitle}
                  onChange={(e) => setBuffetTitle(e.target.value)}
                  className="flex-1 h-8.5 text-xs"
                />
              )}
            </div>

            <div className="grid grid-cols-1 lg:grid-cols-2 gap-4">
              <div>
                <FieldLabel>Markdown</FieldLabel>
                <Textarea
                  rows={12}
                  value={markdown}
                  onChange={(e) => setMarkdown(e.target.value)}
                  className="font-mono"
                />
              </div>
              <div className="p-4 rounded-xl bg-[var(--bg-canvas)] border border-[var(--border-soft)] overflow-y-auto max-h-[320px]">
                <div className="text-[10px] font-bold uppercase tracking-wider text-[var(--text-muted)] mb-2">
                  Vorschau
                </div>
                <MarkdownView content={markdown} />
              </div>
            </div>

            <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 pt-2 border-t border-[var(--border-soft)]">
              <Input
                type="text"
                value={revSummary}
                onChange={(e) => setRevSummary(e.target.value)}
                placeholder="Kurze Änderungsnotiz (optional)…"
                className="flex-1 h-9 text-xs"
              />
              <Button type="submit">Änderungen speichern</Button>
            </div>
          </form>
        ) : (
          <div className="space-y-4">
            <div className="flex flex-wrap items-center gap-2">
              <Badge variant="neutral">{page.category}</Badge>
              {page.isKirchenvorstandOnly && (
                <Badge variant="accent">
                  <Lock className="w-3 h-3" /> Kirchenvorstand
                </Badge>
              )}
              {page.groupName && <Badge variant="primary">{page.groupName}</Badge>}
            </div>

            <div className="pt-2 border-t border-[var(--border-soft)]">
              <MarkdownView content={page.markdownContent} />
            </div>
          </div>
        )}
      </Card>

      {/* Interactive Buffet / Mitbringliste */}
      {page.enableBuffetList && (
        <Card warm>
          <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 mb-4">
            <div className="flex items-center gap-2.5">
              <Utensils className="w-5 h-5 text-[var(--brand-primary)]" />
              <div>
                <h2 className="text-lg font-bold">
                  {page.buffetTitle || "Mitbring- & Helferliste"}
                </h2>
                <p className="text-xs text-[var(--text-muted)]">
                  {openCount > 0
                    ? `Noch ${openCount} von ${totalCount} Punkten offen`
                    : "Alle Punkte sind besetzt – herzlichen Dank!"}
                </p>
              </div>
            </div>
            <Badge variant={openCount > 0 ? "gold" : "success"}>{pct}% besetzt</Badge>
          </div>

          <div className="h-2 rounded-full bg-[var(--bg-surface)] overflow-hidden mb-5 border border-[var(--border-soft)]">
            <div
              className="h-full bg-[var(--brand-primary)] transition-all"
              style={{ width: `${pct}%` }}
            />
          </div>

          <div className="space-y-2.5">
            {page.buffetItems.map((item) => {
              const isMine = item.claimedByUserId === user.userId;
              const isClaimed = Boolean(item.claimedByUserId);
              return (
                <div
                  key={item.id}
                  className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 p-3.5 rounded-xl bg-[var(--bg-surface)] border border-[var(--border-soft)]"
                >
                  <div className="min-w-0">
                    <div className="flex items-center gap-2">
                      {isClaimed && (
                        <CheckCircle2 className="w-4 h-4 text-[var(--success)] shrink-0" />
                      )}
                      <span className="text-sm font-semibold text-[var(--text-main)]">
                        {item.itemName}
                      </span>
                    </div>
                    <div className="text-xs text-[var(--text-muted)] mt-0.5 flex flex-wrap gap-2">
                      {isClaimed ? (
                        <span className="font-medium text-[var(--brand-primary-text)]">
                          Übernommen von {item.claimedByDisplayName}
                        </span>
                      ) : (
                        <span className="text-[var(--brand-accent-text)] font-medium">
                          Noch offen
                        </span>
                      )}
                      {item.dietaryOrHelperNote && (
                        <Badge variant="neutral">{item.dietaryOrHelperNote}</Badge>
                      )}
                    </div>
                  </div>

                  <div className="flex flex-wrap items-center gap-2 shrink-0">
                    {!isClaimed ? (
                      <>
                        <input
                          type="text"
                          value={claimNotes[item.id] ?? item.dietaryOrHelperNote ?? ""}
                          onChange={(e) =>
                            setClaimNotes((prev) => ({
                              ...prev,
                              [item.id]: e.target.value,
                            }))
                          }
                          placeholder="Notiz (z. B. vegan)"
                          className="h-8 px-2.5 rounded-lg bg-[var(--bg-canvas)] border border-[var(--border-soft)] text-xs w-36"
                        />
                        <Button
                          size="sm"
                          onClick={async () => {
                            await claimBuffetItemAction(
                              item.id,
                              page.slug,
                              claimNotes[item.id] ?? null
                            );
                            router.refresh();
                          }}
                        >
                          Ich bringe das mit
                        </Button>
                      </>
                    ) : (
                      (isMine || user.isAdmin) && (
                        <Button
                          size="sm"
                          variant="outline"
                          onClick={async () => {
                            await unclaimBuffetItemAction(item.id, page.slug);
                            router.refresh();
                          }}
                        >
                          Freigeben
                        </Button>
                      )
                    )}
                    <Button
                      size="sm"
                      variant="ghost"
                      aria-label="Eintrag löschen"
                      onClick={async () => {
                        await deleteBuffetItemAction(item.id, page.slug);
                        router.refresh();
                      }}
                    >
                      <Trash2 className="w-3.5 h-3.5 text-[var(--danger)]" />
                    </Button>
                  </div>
                </div>
              );
            })}
          </div>

          <form onSubmit={handleAddBuffet} className="mt-4 pt-4 border-t border-[var(--border-soft)] flex flex-col sm:flex-row gap-2">
            <input
              type="text"
              required
              value={newItemName}
              onChange={(e) => setNewItemName(e.target.value)}
              placeholder="Neuen Punkt zur Liste hinzufügen (z. B. Apfelsaft, Aufbau)…"
              className="flex-1 h-9.5 px-3 rounded-lg bg-[var(--bg-surface)] border border-[var(--border-soft)] text-sm"
            />
            <input
              type="text"
              value={newItemNote}
              onChange={(e) => setNewItemNote(e.target.value)}
              placeholder="Hinweis (optional)"
              className="sm:w-44 h-9.5 px-3 rounded-lg bg-[var(--bg-surface)] border border-[var(--border-soft)] text-sm"
            />
            <Button type="submit" size="md">
              <Plus className="w-4 h-4" />
              <span>Hinzufügen</span>
            </Button>
          </form>
        </Card>
      )}

      {/* Revision History */}
      {showHistory && (
        <Card>
          <h2 className="text-sm font-bold mb-3">Änderungshistorie</h2>
          <div className="divide-y divide-[var(--border-soft)]">
            {(page.revisions ?? []).map((r) => (
              <div key={r.id} className="py-2.5 flex items-center justify-between text-xs">
                <div>
                  <span className="font-semibold text-[var(--text-main)]">
                    {r.summary || "Bearbeitung"}
                  </span>
                  <span className="text-[var(--text-muted)]">
                    {" "}
                    · {r.editedByDisplayName ?? "Mitglied"}
                  </span>
                </div>
                <span className="text-[var(--text-muted)]">
                  {formatIsoTimestamp(r.editedAt)}
                </span>
              </div>
            ))}
          </div>
        </Card>
      )}
    </div>
  );
}
