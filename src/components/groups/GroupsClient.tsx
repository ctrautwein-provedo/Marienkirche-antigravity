"use client";

import {
  ArrowRight,
  Check,
  ChevronRight,
  Clock,
  HandHeart,
  HeartHandshake,
  Leaf,
  MapPin,
  Music,
  Plus,
  Search,
  Sparkles,
  Users,
  Utensils,
} from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useMemo, useState } from "react";
import {
  claimBuffetItemAction,
  createGroupAction,
  joinGroupAction,
} from "@/app/actions/portal";
import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Card } from "@/components/ui/Card";
import { FilterBar } from "@/components/ui/FilterBar";
import { FieldLabel, Input, Select, Textarea } from "@/components/ui/FormControls";
import { IconTile, type IconTileTone } from "@/components/ui/IconTile";
import { Modal } from "@/components/ui/Modal";
import { PageHeader } from "@/components/ui/PageHeader";
import {
  CurrentUserContext,
  GroupCategory,
  GroupJoinMode,
  ParishGroupWithMembers,
  WikiPage,
} from "@/lib/types";

const CATEGORIES: Array<GroupCategory | "Alle"> = [
  "Alle",
  "Musik",
  "Gemeindeleben",
  "Jugend",
  "Seelsorge",
  "Ausschuss",
];

function categoryIcon(cat: GroupCategory) {
  switch (cat) {
    case "Musik":
      return <Music className="w-4 h-4" />;
    case "Ausschuss":
      return <Leaf className="w-4 h-4" />;
    case "Seelsorge":
      return <HeartHandshake className="w-4 h-4" />;
    case "Jugend":
      return <Sparkles className="w-4 h-4" />;
    default:
      return <Users className="w-4 h-4" />;
  }
}

function categoryTone(cat: GroupCategory): IconTileTone {
  switch (cat) {
    case "Musik":
      return "accent";
    case "Ausschuss":
      return "gold";
    case "Seelsorge":
      return "success";
    case "Jugend":
      return "gold";
    default:
      return "primary";
  }
}

export function GroupsClient({
  user,
  groups,
  buffetPages = [],
}: {
  user: CurrentUserContext;
  groups: ParishGroupWithMembers[];
  buffetPages?: WikiPage[];
}) {
  const router = useRouter();
  const [catFilter, setCatFilter] = useState<GroupCategory | "Alle">("Alle");
  const [onlyMine, setOnlyMine] = useState(false);
  const [search, setSearch] = useState("");
  const [busyId, setBusyId] = useState<number | null>(null);
  const [claimingItemId, setClaimingItemId] = useState<number | null>(null);
  const [feedback, setFeedback] = useState<string | null>(null);

  const [modalOpen, setModalOpen] = useState(false);
  const [name, setName] = useState("");
  const [description, setDescription] = useState("");
  const [category, setCategory] = useState<GroupCategory>("Gemeindeleben");
  const [joinMode, setJoinMode] = useState<GroupJoinMode>("Open");
  const [schedule, setSchedule] = useState("");
  const [place, setPlace] = useState("Pfarrhaus, Dorstigstraße 5");

  const filtered = useMemo(() => {
    const q = search.trim().toLowerCase();
    return groups.filter((g) => {
      if (catFilter !== "Alle" && g.category !== catFilter) return false;
      const isMine = g.memberships.some(
        (m) => m.userId === user.userId && m.status === "Active"
      );
      if (onlyMine && !isMine) return false;
      if (
        q &&
        !g.name.toLowerCase().includes(q) &&
        !g.description.toLowerCase().includes(q)
      ) {
        return false;
      }
      return true;
    });
  }, [groups, catFilter, onlyMine, search, user.userId]);

  async function handleJoin(groupId: number) {
    setBusyId(groupId);
    setFeedback(null);
    const res = await joinGroupAction(groupId);
    setBusyId(null);
    if (!res.ok) {
      setFeedback(res.error);
      return;
    }
    setFeedback(
      res.data === "joined"
        ? "Sie sind der Gruppe beigetreten."
        : "Ihre Beitrittsanfrage wurde gesendet."
    );
    router.refresh();
  }

  async function handleQuickClaim(itemId: number, slug: string) {
    setClaimingItemId(itemId);
    setFeedback(null);
    const res = await claimBuffetItemAction(itemId, slug, null);
    setClaimingItemId(null);
    if (!res.ok) {
      setFeedback(res.error);
      return;
    }
    setFeedback("Vielen Dank! Sie haben den Beitrag übernommen.");
    router.refresh();
  }

  async function handleCreate(e: React.FormEvent) {
    e.preventDefault();
    const res = await createGroupAction({
      name,
      description,
      category,
      joinMode,
      regularScheduleText: schedule,
      meetingPlace: place,
    });
    if (!res.ok) {
      setFeedback(res.error);
      return;
    }
    setModalOpen(false);
    setName("");
    setDescription("");
    router.push(`/gruppen/${res.data}`);
  }

  return (
    <div className="space-y-6">
      <PageHeader
        overline="Gemeindeleben"
        title="Gruppen & Kreise"
        subtitle="Chöre, Bläser, Ausschüsse, Jugend- und Gesprächskreise der Marienkirchgemeinde."
        actions={
          user.isAdmin ? (
            <Button size="md" onClick={() => setModalOpen(true)}>
              <Plus className="w-4 h-4" />
              <span>Neue Gruppe</span>
            </Button>
          ) : undefined
        }
      />

      {feedback && (
        <div className="px-4 py-3 rounded-[14px] bg-[var(--brand-primary-soft)] text-[var(--brand-primary-text)] text-sm font-medium">
          {feedback}
        </div>
      )}

      {/* Framed Stitch Toolbar */}
      <FilterBar>
        <div className="flex flex-wrap items-center gap-1.5">
          {CATEGORIES.map((c) => (
            <button
              key={c}
              type="button"
              onClick={() => setCatFilter(c)}
              className={`px-3 py-1.5 rounded-full text-xs font-semibold border cursor-pointer transition-colors ${
                catFilter === c
                  ? "bg-[var(--brand-primary)] text-white border-transparent"
                  : "bg-[var(--bg-subtle)] text-[var(--text-muted)] border-[var(--border-soft)] hover:text-[var(--text-main)]"
              }`}
            >
              {c}
            </button>
          ))}

          <label className="inline-flex items-center gap-2 px-3 py-1.5 rounded-full text-xs font-semibold border border-[var(--border-soft)] bg-[var(--bg-subtle)] cursor-pointer text-[var(--text-main)]">
            <input
              type="checkbox"
              checked={onlyMine}
              onChange={(e) => setOnlyMine(e.target.checked)}
              className="accent-[var(--brand-primary)]"
            />
            <span>Meine Gruppen</span>
          </label>
        </div>

        <div className="relative w-full md:w-64">
          <Search className="w-3.5 h-3.5 text-[var(--text-muted)] absolute left-3 top-1/2 -translate-y-1/2" />
          <Input
            type="text"
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            placeholder="Gruppen suchen…"
            className="pl-8 h-9 text-xs"
          />
        </div>
      </FilterBar>

      {/* 2-Column Editorial Grid (8 / 4) */}
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-6 items-start">
        {/* Left: 2-Column Group Cards Grid */}
        <div className="lg:col-span-8 grid grid-cols-1 md:grid-cols-2 gap-4">
          {filtered.map((g) => {
            const myMem = g.memberships.find((m) => m.userId === user.userId);
            const activeCount = g.memberships.filter(
              (m) => m.status === "Active"
            ).length;
            return (
              <Card
                key={g.id}
                interactive
                className="flex flex-col justify-between gap-4"
              >
                <div className="space-y-3">
                  <div className="flex items-start justify-between gap-2">
                    <div className="flex items-center gap-3 min-w-0">
                      <IconTile size="md" tone={categoryTone(g.category)}>
                        {categoryIcon(g.category)}
                      </IconTile>
                      <div className="min-w-0">
                        <Link
                          href={`/gruppen/${g.id}`}
                          className="text-[15px] font-bold text-[var(--text-main)] hover:text-[var(--brand-primary-text)] block truncate"
                        >
                          {g.name}
                        </Link>
                        <span className="text-[11px] font-medium text-[var(--text-muted)]">
                          {g.category} · {activeCount} Mitglieder
                        </span>
                      </div>
                    </div>
                    {myMem?.status === "Active" ? (
                      <Badge variant="primary">Mitglied ✓</Badge>
                    ) : myMem?.status === "Pending" ? (
                      <Badge variant="gold">Angefragt</Badge>
                    ) : (
                      <Badge variant={g.joinMode === "Open" ? "gold" : "neutral"}>
                        {g.joinMode === "Open"
                          ? "Offen"
                          : g.joinMode === "RequestToJoin"
                          ? "Auf Anfrage"
                          : "Einladung"}
                      </Badge>
                    )}
                  </div>

                  <p className="text-xs text-[var(--text-muted)] line-clamp-3 leading-relaxed">
                    {g.description}
                  </p>

                  <div className="space-y-1 text-[11px] text-[var(--text-muted)] pt-0.5">
                    {g.regularScheduleText && (
                      <div className="flex items-center gap-1.5">
                        <Clock className="w-3.5 h-3.5 shrink-0 text-[var(--brand-primary-text)]" />
                        <span className="truncate">{g.regularScheduleText}</span>
                      </div>
                    )}
                    {g.meetingPlace && (
                      <div className="flex items-center gap-1.5">
                        <MapPin className="w-3.5 h-3.5 shrink-0 text-[var(--brand-accent)]" />
                        <span className="truncate">{g.meetingPlace}</span>
                      </div>
                    )}
                  </div>
                </div>

                <div className="flex items-center justify-between gap-2 pt-3 border-t border-[var(--border-soft)]">
                  {!myMem && g.joinMode !== "InviteOnly" ? (
                    <Button
                      size="sm"
                      variant="soft"
                      disabled={busyId === g.id}
                      onClick={() => handleJoin(g.id)}
                    >
                      {g.joinMode === "Open" ? "Beitreten" : "Anfragen"}
                    </Button>
                  ) : (
                    <span />
                  )}
                  <Link
                    href={`/gruppen/${g.id}`}
                    className="inline-flex items-center gap-1 text-xs font-semibold text-[var(--brand-primary-text)] hover:underline"
                  >
                    <span>Details</span>
                    <ChevronRight className="w-3.5 h-3.5" />
                  </Link>
                </div>
              </Card>
            );
          })}
        </div>

        {/* Right: Aktive Mitbringlisten Sidebar (4 cols) */}
        <div className="lg:col-span-4 space-y-5">
          <Card>
            <div className="flex items-center justify-between gap-2 mb-4">
              <div className="flex items-center gap-2.5">
                <IconTile size="sm" tone="gold">
                  <Utensils className="w-4 h-4" />
                </IconTile>
                <div>
                  <h2 className="text-base font-bold text-[var(--text-main)]">
                    Aktive Mitbringlisten
                  </h2>
                  <p className="text-xs text-[var(--text-muted)]">
                    Direkt beim Mithelfen eintragen
                  </p>
                </div>
              </div>
              <Badge variant="gold">{buffetPages.length}</Badge>
            </div>

            {buffetPages.length === 0 ? (
              <p className="text-xs text-[var(--text-muted)] py-2">
                Aktuell sind keine Mitbringlisten aktiv.
              </p>
            ) : (
              <div className="space-y-4">
                {buffetPages.slice(0, 3).map((page) => {
                  const openCount = page.buffetItems.filter(
                    (i) => !i.claimedByUserId
                  ).length;
                  return (
                    <div
                      key={page.id}
                      className="p-3.5 rounded-xl bg-[var(--bg-subtle)]/70 border border-[var(--border-soft)] space-y-2.5"
                    >
                      <div className="flex items-start justify-between gap-2">
                        <Link
                          href={`/wiki/${page.slug}`}
                          className="text-sm font-bold text-[var(--text-main)] hover:text-[var(--brand-primary-text)] leading-snug"
                        >
                          {page.buffetTitle || page.title}
                        </Link>
                        <Badge variant={openCount > 0 ? "accent" : "success"}>
                          {openCount > 0 ? `${openCount} offen` : "Komplett"}
                        </Badge>
                      </div>

                      <div className="divide-y divide-[var(--border-soft)]">
                        {page.buffetItems.slice(0, 4).map((item) => {
                          const isClaimed = Boolean(item.claimedByUserId);
                          return (
                            <div
                              key={item.id}
                              className="py-2 first:pt-0 last:pb-0 flex items-center justify-between gap-2 text-xs"
                            >
                              <div className="flex items-center gap-2 min-w-0">
                                <span
                                  className={`w-4 h-4 rounded flex items-center justify-center shrink-0 ${
                                    isClaimed
                                      ? "bg-[var(--brand-primary-soft)] text-[var(--brand-primary-text)]"
                                      : "border border-[var(--border-strong)] bg-[var(--bg-surface)]"
                                  }`}
                                >
                                  {isClaimed && <Check className="w-3 h-3" />}
                                </span>
                                <span
                                  className={`truncate ${
                                    isClaimed
                                      ? "text-[var(--text-muted)]"
                                      : "font-medium text-[var(--text-main)]"
                                  }`}
                                >
                                  {item.itemName}
                                </span>
                              </div>
                              {isClaimed ? (
                                <span className="text-[11px] text-[var(--text-muted)] truncate max-w-[95px] shrink-0">
                                  {item.claimedByDisplayName?.split(" ")[0] ?? "Belegt"}
                                </span>
                              ) : (
                                <Button
                                  size="sm"
                                  variant="soft"
                                  disabled={claimingItemId === item.id}
                                  onClick={() => handleQuickClaim(item.id, page.slug)}
                                  className="h-6 px-2 text-[11px] shrink-0"
                                >
                                  {claimingItemId === item.id ? "…" : "Eintragen"}
                                </Button>
                              )}
                            </div>
                          );
                        })}
                      </div>

                      <Link
                        href={`/wiki/${page.slug}`}
                        className="inline-flex items-center gap-1 text-[11px] font-semibold text-[var(--brand-primary-text)] hover:underline"
                      >
                        <span>Ganze Liste öffnen</span>
                        <ChevronRight className="w-3 h-3" />
                      </Link>
                    </div>
                  );
                })}
              </div>
            )}

            <Link href="/mithelfen" className="block mt-4">
              <Button variant="outline" size="sm" className="w-full justify-between">
                <span className="inline-flex items-center gap-1.5">
                  <HandHeart className="w-3.5 h-3.5 text-[var(--brand-accent)]" />
                  <span>Alle Mithelfen-Listen</span>
                </span>
                <ArrowRight className="w-3.5 h-3.5" />
              </Button>
            </Link>
          </Card>
        </div>
      </div>

      <Modal
        open={modalOpen}
        onClose={() => setModalOpen(false)}
        title="Neue Gruppe anlegen"
      >
        <form onSubmit={handleCreate} className="space-y-3.5">
          <div>
            <FieldLabel>Gruppenname *</FieldLabel>
            <Input
              type="text"
              required
              value={name}
              onChange={(e) => setName(e.target.value)}
            />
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
          <div className="grid grid-cols-2 gap-3">
            <div>
              <FieldLabel>Kategorie</FieldLabel>
              <Select
                value={category}
                onChange={(e) => setCategory(e.target.value as GroupCategory)}
              >
                <option value="Musik">Musik</option>
                <option value="Gemeindeleben">Gemeindeleben</option>
                <option value="Jugend">Jugend</option>
                <option value="Seelsorge">Seelsorge</option>
                <option value="Ausschuss">Ausschuss</option>
              </Select>
            </div>
            <div>
              <FieldLabel>Beitrittsmodus</FieldLabel>
              <Select
                value={joinMode}
                onChange={(e) => setJoinMode(e.target.value as GroupJoinMode)}
              >
                <option value="Open">Offen</option>
                <option value="RequestToJoin">Auf Anfrage</option>
                <option value="InviteOnly">Nur auf Einladung</option>
              </Select>
            </div>
          </div>
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <div>
              <FieldLabel>Treffzeit</FieldLabel>
              <Input
                type="text"
                value={schedule}
                onChange={(e) => setSchedule(e.target.value)}
                placeholder="z. B. Donnerstags 19:00 Uhr"
              />
            </div>
            <div>
              <FieldLabel>Treffpunkt</FieldLabel>
              <Input
                type="text"
                value={place}
                onChange={(e) => setPlace(e.target.value)}
              />
            </div>
          </div>
          <div className="flex justify-end gap-2 pt-2 border-t border-[var(--border-soft)]">
            <Button type="button" variant="outline" onClick={() => setModalOpen(false)}>
              Abbrechen
            </Button>
            <Button type="submit">Gruppe anlegen</Button>
          </div>
        </form>
      </Modal>
    </div>
  );
}
