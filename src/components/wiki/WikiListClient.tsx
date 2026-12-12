"use client";

import { BookOpen, HandHeart, Lock, Plus, Search, Users } from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useMemo, useState } from "react";
import { saveWikiPageAction } from "@/app/actions/portal";
import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Card } from "@/components/ui/Card";
import { FilterBar } from "@/components/ui/FilterBar";
import { FieldLabel, Input, Select, Textarea } from "@/components/ui/FormControls";
import { IconTile } from "@/components/ui/IconTile";
import { Modal } from "@/components/ui/Modal";
import { PageHeader } from "@/components/ui/PageHeader";
import { CurrentUserContext, ParishGroupWithMembers, WikiPage } from "@/lib/types";

export function WikiListClient({
  user,
  pages,
  myGroups,
  mode = "wiki",
  initialTab,
}: {
  user: CurrentUserContext;
  pages: WikiPage[];
  myGroups: ParishGroupWithMembers[];
  mode?: "wiki" | "mithelfen";
  initialTab: "all" | "kv";
}) {
  const isMithelfen = mode === "mithelfen";
  const router = useRouter();
  const [tab, setTab] = useState<"all" | "groups" | "kv">(initialTab);
  const [query, setQuery] = useState("");
  const [modalOpen, setModalOpen] = useState(false);

  const [title, setTitle] = useState("");
  const [category, setCategory] = useState(isMithelfen ? "Feste & Aktionen" : "Allgemein");
  const [groupId, setGroupId] = useState("");
  const [isKvOnly, setIsKvOnly] = useState(false);
  const [enableBuffet, setEnableBuffet] = useState(isMithelfen);
  const [buffetTitle, setBuffetTitle] = useState("Mithelfen- & Mitbringliste");
  const [markdown, setMarkdown] = useState("## Hinweise\n\n- Bitte hier Hinweise ergänzen.");
  const [error, setError] = useState<string | null>(null);

  const filtered = useMemo(() => {
    const q = query.trim().toLowerCase();
    return pages.filter((p) => {
      if (isMithelfen && !p.enableBuffetList) return false;
      if (tab === "groups" && !p.groupId) return false;
      if (tab === "kv" && !p.isKirchenvorstandOnly) return false;
      if (
        q &&
        !p.title.toLowerCase().includes(q) &&
        !p.category.toLowerCase().includes(q)
      ) {
        return false;
      }
      return true;
    });
  }, [pages, isMithelfen, tab, query]);

  async function handleCreate(e: React.FormEvent) {
    e.preventDefault();
    setError(null);
    const res = await saveWikiPageAction({
      title,
      category,
      markdownContent: markdown,
      groupId: groupId ? Number(groupId) : null,
      isKirchenvorstandOnly: isKvOnly,
      enableBuffetList: enableBuffet,
      buffetTitle,
    });
    if (!res.ok) {
      setError(res.error);
      return;
    }
    setModalOpen(false);
    router.push(`/wiki/${res.data}`);
  }

  return (
    <div className="space-y-6">
      <PageHeader
        overline="Gemeindeleben"
        title={isMithelfen ? "Mithelfen" : "Wiki"}
        subtitle={
          isMithelfen
            ? "Interaktive Helfer- und Mitbringlisten für Gemeindefeste, Konzerte und Kreise."
            : "Gemeinsames Wissen, Leitfäden und Gruppenseiten der Gemeinde."
        }
        actions={
          <Button size="md" onClick={() => setModalOpen(true)}>
            <Plus className="w-4 h-4" />
            <span>{isMithelfen ? "Neue Mithelfen-Liste" : "Neue Wiki-Seite"}</span>
          </Button>
        }
      />

      <FilterBar>
        <div className="flex flex-wrap items-center gap-1.5">
          {[
            { key: "all", label: "Alle" },
            { key: "groups", label: isMithelfen ? "Gruppen-Listen" : "Gruppen-Wikis" },
            ...(user.canAccessKirchenvorstand
              ? [{ key: "kv", label: "KV-Bereich (Vertraulich)" }]
              : []),
          ].map((t) => (
            <button
              key={t.key}
              type="button"
              onClick={() => setTab(t.key as typeof tab)}
              className={`px-3 py-1.5 rounded-full text-xs font-semibold border cursor-pointer transition-colors ${
                tab === t.key
                  ? "bg-[var(--brand-primary)] text-white border-transparent"
                  : "bg-[var(--bg-subtle)] text-[var(--text-muted)] border-[var(--border-soft)] hover:text-[var(--text-main)]"
              }`}
            >
              {t.label}
            </button>
          ))}
        </div>

        <div className="relative w-full md:w-64">
          <Search className="w-3.5 h-3.5 text-[var(--text-muted)] absolute left-3 top-1/2 -translate-y-1/2" />
          <Input
            type="text"
            value={query}
            onChange={(e) => setQuery(e.target.value)}
            placeholder={isMithelfen ? "Mithelfen-Listen suchen…" : "Wiki durchsuchen…"}
            className="pl-8 h-9 text-xs"
          />
        </div>
      </FilterBar>

      <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
        {filtered.map((p) => {
          const openItems = p.buffetItems.filter((b) => !b.claimedByUserId).length;
          const totalItems = p.buffetItems.length;
          return (
            <Link key={p.id} href={`/wiki/${p.slug}`} className="group">
              <Card interactive className="h-full flex flex-col justify-between gap-4">
                <div className="space-y-3">
                  <div className="flex items-start justify-between gap-2">
                    <IconTile
                      size="md"
                      tone={p.isKirchenvorstandOnly ? "accent" : isMithelfen || p.enableBuffetList ? "gold" : "primary"}
                    >
                      {p.enableBuffetList ? (
                        <HandHeart className="w-4 h-4" />
                      ) : (
                        <BookOpen className="w-4 h-4" />
                      )}
                    </IconTile>
                    <div className="flex flex-wrap justify-end gap-1.5">
                      <Badge variant="neutral">{p.category}</Badge>
                      {p.isKirchenvorstandOnly && (
                        <Badge variant="accent">
                          <Lock className="w-3 h-3" /> KV-Intern
                        </Badge>
                      )}
                    </div>
                  </div>

                  <div>
                    <h2 className="text-base font-bold text-[var(--text-main)] group-hover:text-[var(--brand-primary-text)] transition-colors">
                      {p.title}
                    </h2>
                    {p.groupName && (
                      <div className="mt-1.5">
                        <Badge variant="primary">
                          <Users className="w-3 h-3" /> {p.groupName}
                        </Badge>
                      </div>
                    )}
                  </div>
                </div>

                {p.enableBuffetList ? (
                  <div className="pt-3 border-t border-[var(--border-soft)] space-y-2 text-xs">
                    <div className="flex items-center justify-between">
                      <span className="inline-flex items-center gap-1.5 text-[var(--text-muted)]">
                        <HandHeart className="w-3.5 h-3.5 text-[var(--brand-primary-text)]" />
                        <span>Mithelfen</span>
                      </span>
                      <Badge variant={openItems > 0 ? "gold" : "success"}>
                        {openItems > 0
                          ? `${openItems} von ${totalItems} offen`
                          : "Alles besetzt"}
                      </Badge>
                    </div>
                    {totalItems > 0 && (
                      <div className="h-1.5 rounded-full bg-[var(--bg-subtle)] overflow-hidden">
                        <div
                          className="h-full rounded-full bg-[var(--brand-primary)] transition-all"
                          style={{
                            width: `${Math.round(((totalItems - openItems) / totalItems) * 100)}%`,
                          }}
                        />
                      </div>
                    )}
                  </div>
                ) : (
                  <div className="pt-3 border-t border-[var(--border-soft)] flex items-center justify-between text-xs text-[var(--text-muted)]">
                    <span className="inline-flex items-center gap-1.5">
                      <BookOpen className="w-3.5 h-3.5" />
                      <span>Wissensseite</span>
                    </span>
                    <span className="font-semibold text-[var(--brand-primary-text)]">
                      Lesen →
                    </span>
                  </div>
                )}
              </Card>
            </Link>
          );
        })}
      </div>

      <Modal
        open={modalOpen}
        onClose={() => setModalOpen(false)}
        title={isMithelfen ? "Neue Mithelfen-Liste" : "Neue Wiki-Seite"}
        maxWidth="max-w-2xl"
      >
        <form onSubmit={handleCreate} className="space-y-3.5">
          {error && (
            <div className="p-2.5 rounded-lg bg-[var(--danger-soft)] text-[var(--danger)] text-xs">
              {error}
            </div>
          )}
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <div>
              <FieldLabel>Titel *</FieldLabel>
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

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3 items-end">
            <div>
              <FieldLabel>Sichtbarkeit / Gruppe</FieldLabel>
              <Select
                value={groupId}
                disabled={isKvOnly}
                onChange={(e) => setGroupId(e.target.value)}
              >
                <option value="">Gesamte Gemeinde</option>
                {myGroups.map((g) => (
                  <option key={g.id} value={g.id}>
                    Nur Gruppe: {g.name}
                  </option>
                ))}
              </Select>
            </div>
            {user.canAccessKirchenvorstand && (
              <label className="inline-flex items-center gap-2 text-xs font-semibold h-9.5 px-3 rounded-[10px] border border-[var(--border-soft)] bg-[var(--bg-surface)] cursor-pointer">
                <input
                  type="checkbox"
                  checked={isKvOnly}
                  onChange={(e) => setIsKvOnly(e.target.checked)}
                  className="accent-[var(--brand-primary)]"
                />
                <span>Vertraulich nur für Kirchenvorstand</span>
              </label>
            )}
          </div>

          <div className="flex flex-wrap items-center gap-3">
            <label className="inline-flex items-center gap-2 text-xs font-semibold cursor-pointer">
              <input
                type="checkbox"
                checked={enableBuffet}
                onChange={(e) => setEnableBuffet(e.target.checked)}
                className="accent-[var(--brand-primary)]"
              />
              <span>Interaktive Mithelfen-Liste aktivieren</span>
            </label>
            {enableBuffet && (
              <Input
                type="text"
                value={buffetTitle}
                onChange={(e) => setBuffetTitle(e.target.value)}
                placeholder="Überschrift der Liste"
                className="flex-1 h-8.5 text-xs"
              />
            )}
          </div>

          <div>
            <FieldLabel>Inhalt (Markdown)</FieldLabel>
            <Textarea
              rows={6}
              value={markdown}
              onChange={(e) => setMarkdown(e.target.value)}
              className="font-mono"
            />
          </div>

          <div className="flex justify-end gap-2 pt-2 border-t border-[var(--border-soft)]">
            <Button type="button" variant="outline" onClick={() => setModalOpen(false)}>
              Abbrechen
            </Button>
            <Button type="submit">Erstellen</Button>
          </div>
        </form>
      </Modal>
    </div>
  );
}
