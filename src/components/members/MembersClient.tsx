"use client";

import { MessageSquare, Phone, Search } from "lucide-react";
import { useRouter } from "next/navigation";
import { useMemo, useState } from "react";
import { startDirectMessageAction } from "@/app/actions/portal";
import { Avatar } from "@/components/ui/Avatar";
import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Card } from "@/components/ui/Card";
import { FilterBar } from "@/components/ui/FilterBar";
import { Input } from "@/components/ui/FormControls";
import { PageHeader } from "@/components/ui/PageHeader";
import { CurrentUserContext, ParishGroupWithMembers, UserProfile } from "@/lib/types";

export function MembersClient({
  user,
  profiles,
  groups,
  initialQuery,
}: {
  user: CurrentUserContext;
  profiles: UserProfile[];
  groups: ParishGroupWithMembers[];
  initialQuery: string;
}) {
  const router = useRouter();
  const [query, setQuery] = useState(initialQuery);
  const [roleFilter, setRoleFilter] = useState<string>("all");
  const [busyUserId, setBusyUserId] = useState<string | null>(null);

  const groupsByUser = useMemo(() => {
    const map = new Map<string, string[]>();
    for (const g of groups) {
      for (const m of g.memberships) {
        if (m.status === "Active") {
          const list = map.get(m.userId) ?? [];
          list.push(g.name);
          map.set(m.userId, list);
        }
      }
    }
    return map;
  }, [groups]);

  const filtered = useMemo(() => {
    const q = query.trim().toLowerCase();
    return profiles.filter((p) => {
      if (roleFilter === "hauptamt" && !p.roles.includes("Mitarbeiter") && !p.roles.includes("Admin")) {
        return false;
      }
      if (roleFilter === "kv" && !p.roles.includes("Kirchenvorstand")) {
        return false;
      }
      if (!q) return true;
      return (
        p.displayName.toLowerCase().includes(q) ||
        (p.bio && p.bio.toLowerCase().includes(q)) ||
        (groupsByUser.get(p.id) ?? []).some((g) => g.toLowerCase().includes(q))
      );
    });
  }, [profiles, query, roleFilter, groupsByUser]);

  async function handleStartDm(targetId: string) {
    setBusyUserId(targetId);
    const res = await startDirectMessageAction(targetId);
    setBusyUserId(null);
    if (res.ok && res.data) {
      router.push(`/chat?channel=${res.data}`);
    }
  }

  return (
    <div className="space-y-6">
      <PageHeader
        overline="Gemeindeleben"
        title="Mitgliederverzeichnis"
        subtitle={`${profiles.length} freigeschaltete Gemeindemitglieder und Hauptamtliche.`}
      />

      <FilterBar>
        <div className="flex flex-wrap items-center gap-1.5">
          {[
            { key: "all", label: `Alle (${profiles.length})` },
            { key: "kv", label: "Kirchenvorstand" },
            { key: "hauptamt", label: "Hauptamtliche" },
          ].map((opt) => (
            <button
              key={opt.key}
              type="button"
              onClick={() => setRoleFilter(opt.key)}
              className={`px-3 py-1.5 rounded-full text-xs font-semibold border cursor-pointer transition-colors ${
                roleFilter === opt.key
                  ? "bg-[var(--brand-primary)] text-white border-transparent"
                  : "bg-[var(--bg-subtle)] text-[var(--text-muted)] border-[var(--border-soft)] hover:text-[var(--text-main)]"
              }`}
            >
              {opt.label}
            </button>
          ))}
        </div>

        <div className="relative w-full sm:w-72">
          <Search className="w-3.5 h-3.5 text-[var(--text-muted)] absolute left-3 top-1/2 -translate-y-1/2" />
          <Input
            type="text"
            value={query}
            onChange={(e) => setQuery(e.target.value)}
            placeholder="Name, Gruppe oder Aufgabe…"
            className="pl-8 h-9 text-xs"
          />
        </div>
      </FilterBar>

      <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
        {filtered.map((p) => {
          const memberGroups = groupsByUser.get(p.id) ?? [];
          const showPhone =
            Boolean(p.phoneNumber) &&
            (p.phoneVisibleToMembers || p.id === user.userId || user.isAdmin);
          const roleLabels = p.roles.filter((r) => r !== "Benutzer");

          return (
            <Card key={p.id} interactive className="flex flex-col justify-between gap-4">
              <div className="space-y-3">
                <div className="flex items-start gap-3">
                  <Avatar name={p.displayName} size="lg" />
                  <div className="min-w-0 flex-1">
                    <div className="text-[15px] font-bold text-[var(--text-main)] truncate">
                      {p.displayName}
                    </div>
                    <div className="flex flex-wrap gap-1 mt-1">
                      {roleLabels.length > 0 ? (
                        roleLabels.map((r) => (
                          <Badge key={r} variant="primary">
                            {r}
                          </Badge>
                        ))
                      ) : (
                        <Badge variant="neutral">Mitglied</Badge>
                      )}
                    </div>
                  </div>
                </div>

                {p.bio && (
                  <p className="text-xs text-[var(--text-muted)] leading-relaxed line-clamp-3">
                    {p.bio}
                  </p>
                )}

                {memberGroups.length > 0 && (
                  <div className="flex flex-wrap gap-1">
                    {memberGroups.slice(0, 3).map((g) => (
                      <Badge key={g} variant="neutral">
                        {g}
                      </Badge>
                    ))}
                    {memberGroups.length > 3 && (
                      <Badge variant="neutral">+{memberGroups.length - 3}</Badge>
                    )}
                  </div>
                )}

                {showPhone && (
                  <div className="flex items-center gap-1.5 text-xs text-[var(--text-muted)]">
                    <Phone className="w-3.5 h-3.5 text-[var(--brand-primary-text)]" />
                    <span>{p.phoneNumber}</span>
                  </div>
                )}
              </div>

              {p.id !== user.userId && (
                <div className="pt-3 border-t border-[var(--border-soft)] flex justify-end">
                  <Button
                    size="sm"
                    variant="soft"
                    disabled={busyUserId === p.id}
                    onClick={() => handleStartDm(p.id)}
                  >
                    <MessageSquare className="w-3.5 h-3.5" />
                    <span>Nachricht senden</span>
                  </Button>
                </div>
              )}
            </Card>
          );
        })}
      </div>
    </div>
  );
}
