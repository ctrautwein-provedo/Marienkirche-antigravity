"use client";

import {
  Check,
  Download,
  Link2,
  Mail,
  Shield,
  Trash2,
  UserCheck,
  Users,
  X,
} from "lucide-react";
import { useRouter } from "next/navigation";
import { useState } from "react";
import {
  approveRegistrationAction,
  createInvitationAction,
  rejectRegistrationAction,
  revokeInvitationAction,
  updateUserAdminAction,
} from "@/app/actions/portal";
import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Card } from "@/components/ui/Card";
import { FilterBar, SegmentedControl } from "@/components/ui/FilterBar";
import { Input, Select } from "@/components/ui/FormControls";
import { IconTile } from "@/components/ui/IconTile";
import { PageHeader } from "@/components/ui/PageHeader";
import { getInterestLabels } from "@/lib/auth/permissions";
import { formatIsoTimestamp } from "@/lib/format";
import {
  APP_ROLES,
  AppRole,
  CurrentUserContext,
  OutboxEmail,
  ParishGroupWithMembers,
  UserInvitation,
  UserProfile,
} from "@/lib/types";

export function AdminClient({
  user,
  requests,
  allProfiles,
  invitations,
  outbox,
  groups,
}: {
  user: CurrentUserContext;
  requests: UserProfile[];
  allProfiles: UserProfile[];
  invitations: UserInvitation[];
  outbox: OutboxEmail[];
  groups: ParishGroupWithMembers[];
}) {
  const router = useRouter();
  const [tab, setTab] = useState<"registrations" | "users" | "invites" | "export">(
    "registrations"
  );
  const [invEmail, setInvEmail] = useState("");
  const [invRole, setInvRole] = useState<AppRole>("Benutzer");
  const [invGroupId, setInvGroupId] = useState("");
  const [lastToken, setLastToken] = useState<string | null>(null);
  const [feedback, setFeedback] = useState<string | null>(null);

  const pending = requests.filter((r) => r.approvalStatus === "Pending");

  async function handleToggleRole(profile: UserProfile, role: AppRole) {
    const has = profile.roles.includes(role);
    const next = has
      ? profile.roles.filter((r) => r !== role)
      : [...profile.roles, role];
    await updateUserAdminAction(profile.id, next, profile.isActive);
    router.refresh();
  }

  async function handleToggleActive(profile: UserProfile) {
    await updateUserAdminAction(profile.id, profile.roles, !profile.isActive);
    router.refresh();
  }

  async function handleCreateInvite(e: React.FormEvent) {
    e.preventDefault();
    const res = await createInvitationAction({
      email: invEmail,
      assignedRole: invRole,
      targetGroupId: invGroupId ? Number(invGroupId) : null,
    });
    if (res.ok && res.data) {
      setInvEmail("");
      setLastToken(res.data);
      setFeedback("Einladungslink erstellt.");
      router.refresh();
    } else if (!res.ok) {
      setFeedback(res.error);
    }
  }

  return (
    <div className="space-y-6">
      <PageHeader
        overline="Leitung"
        title="Verwaltung"
        subtitle="Registrierungen prüfen, Benutzerrollen verwalten, Einladungslinks und Datenexport."
      />

      {/* KPI Summary Strip */}
      <div className="grid grid-cols-2 lg:grid-cols-4 gap-3.5">
        <Card padding="sm" className="flex items-center gap-3">
          <IconTile size="md" tone={pending.length > 0 ? "accent" : "success"}>
            <UserCheck className="w-4 h-4" />
          </IconTile>
          <div>
            <div className="text-xs font-semibold text-[var(--text-muted)]">Offen</div>
            <div className="text-xl font-bold">{pending.length}</div>
          </div>
        </Card>
        <Card padding="sm" className="flex items-center gap-3">
          <IconTile size="md" tone="primary">
            <Users className="w-4 h-4" />
          </IconTile>
          <div>
            <div className="text-xs font-semibold text-[var(--text-muted)]">Mitglieder</div>
            <div className="text-xl font-bold">{allProfiles.length}</div>
          </div>
        </Card>
        <Card padding="sm" className="flex items-center gap-3">
          <IconTile size="md" tone="gold">
            <Link2 className="w-4 h-4" />
          </IconTile>
          <div>
            <div className="text-xs font-semibold text-[var(--text-muted)]">Einladungen</div>
            <div className="text-xl font-bold">{invitations.length}</div>
          </div>
        </Card>
        <Card padding="sm" className="flex items-center gap-3">
          <IconTile size="md" tone="neutral">
            <Mail className="w-4 h-4" />
          </IconTile>
          <div>
            <div className="text-xs font-semibold text-[var(--text-muted)]">Postausgang</div>
            <div className="text-xl font-bold">{outbox.length}</div>
          </div>
        </Card>
      </div>

      {feedback && (
        <div className="px-4 py-3 rounded-[14px] bg-[var(--success-soft)] text-[var(--success)] text-sm font-medium">
          {feedback}
        </div>
      )}

      {/* Framed Stitch Toolbar Tabs */}
      <FilterBar>
        <SegmentedControl
          value={tab}
          onChange={setTab}
          options={[
            {
              value: "registrations",
              label: "Registrierungen",
              icon: <UserCheck className="w-3.5 h-3.5" />,
              count: pending.length > 0 ? pending.length : undefined,
            },
            ...(user.isAdmin
              ? [
                  {
                    value: "users" as const,
                    label: "Benutzer & Rollen",
                    icon: <Users className="w-3.5 h-3.5" />,
                    count: allProfiles.length,
                  },
                  {
                    value: "invites" as const,
                    label: "Einladungen",
                    icon: <Link2 className="w-3.5 h-3.5" />,
                    count: invitations.length,
                  },
                  {
                    value: "export" as const,
                    label: "Postausgang & Export",
                    icon: <Mail className="w-3.5 h-3.5" />,
                  },
                ]
              : []),
          ]}
        />
      </FilterBar>

      {tab === "registrations" && (
        <div className="space-y-3">
          {requests.length === 0 ? (
            <Card>
              <p className="text-sm text-[var(--text-muted)]">
                Keine Registrierungsanfragen vorhanden.
              </p>
            </Card>
          ) : (
            requests.map((r) => (
              <Card key={r.id}>
                <div className="flex flex-col sm:flex-row sm:items-start justify-between gap-4">
                  <div className="space-y-2">
                    <div className="flex flex-wrap items-center gap-2">
                      <span className="text-base font-bold">{r.displayName}</span>
                      <Badge
                        variant={
                          r.approvalStatus === "Pending"
                            ? "gold"
                            : r.approvalStatus === "Approved"
                            ? "success"
                            : "danger"
                        }
                      >
                        {r.approvalStatus === "Pending"
                          ? "Wartet auf Freischaltung"
                          : r.approvalStatus === "Approved"
                          ? "Freigeschaltet"
                          : "Abgelehnt"}
                      </Badge>
                    </div>
                    <div className="text-xs text-[var(--text-muted)]">
                      {r.email} · Eingegangen: {formatIsoTimestamp(r.createdAt)}
                    </div>
                    {r.registrationInterests.length > 0 && (
                      <div className="flex flex-wrap gap-1.5">
                        {getInterestLabels(r.registrationInterests).map((lbl) => (
                          <Badge key={lbl} variant="primary">
                            {lbl}
                          </Badge>
                        ))}
                      </div>
                    )}
                    {r.registrationNote && (
                      <p className="text-xs p-2.5 rounded-lg bg-[var(--bg-subtle)] text-[var(--text-main)]">
                        „{r.registrationNote}“
                      </p>
                    )}
                  </div>

                  {r.approvalStatus === "Pending" && (
                    <div className="flex items-center gap-2 shrink-0">
                      <Button
                        size="sm"
                        onClick={async () => {
                          await approveRegistrationAction(r.id);
                          router.refresh();
                        }}
                      >
                        <Check className="w-3.5 h-3.5" /> Freischalten
                      </Button>
                      <Button
                        size="sm"
                        variant="outline"
                        onClick={async () => {
                          await rejectRegistrationAction(r.id);
                          router.refresh();
                        }}
                      >
                        <X className="w-3.5 h-3.5" /> Ablehnen
                      </Button>
                    </div>
                  )}
                </div>
              </Card>
            ))
          )}
        </div>
      )}

      {tab === "users" && user.isAdmin && (
        <div className="space-y-3">
          {allProfiles.map((p) => (
            <Card key={p.id} padding="sm">
              <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-3">
                <div>
                  <div className="flex items-center gap-2">
                    <span className="text-sm font-bold">{p.displayName}</span>
                    {!p.isActive && <Badge variant="danger">Deaktiviert</Badge>}
                  </div>
                  <div className="text-xs text-[var(--text-muted)]">{p.email}</div>
                </div>

                <div className="flex flex-wrap items-center gap-2">
                  {APP_ROLES.map((role) => {
                    const active = p.roles.includes(role);
                    return (
                      <button
                        key={role}
                        type="button"
                        onClick={() => handleToggleRole(p, role)}
                        className={`px-2.5 py-1 rounded-full text-xs font-semibold border cursor-pointer transition-colors ${
                          active
                            ? "bg-[var(--brand-primary-soft)] text-[var(--brand-primary-text)] border-[var(--brand-primary)]/30"
                            : "bg-[var(--bg-canvas)] text-[var(--text-muted)] border-[var(--border-soft)]"
                        }`}
                      >
                        <Shield className="w-3 h-3 inline mr-1" />
                        {role}
                      </button>
                    );
                  })}
                  <Button
                    size="sm"
                    variant="outline"
                    onClick={() => handleToggleActive(p)}
                  >
                    {p.isActive ? "Deaktivieren" : "Aktivieren"}
                  </Button>
                </div>
              </div>
            </Card>
          ))}
        </div>
      )}

      {tab === "invites" && user.isAdmin && (
        <div className="space-y-5">
          <Card>
            <h2 className="text-sm font-bold mb-3">Neuen Einladungslink erstellen</h2>
            <form onSubmit={handleCreateInvite} className="grid grid-cols-1 sm:grid-cols-4 gap-2.5">
              <Input
                type="email"
                required
                value={invEmail}
                onChange={(e) => setInvEmail(e.target.value)}
                placeholder="E-Mail-Adresse *"
              />
              <Select
                value={invRole}
                onChange={(e) => setInvRole(e.target.value as AppRole)}
              >
                {APP_ROLES.map((r) => (
                  <option key={r} value={r}>
                    {r}
                  </option>
                ))}
              </Select>
              <Select
                value={invGroupId}
                onChange={(e) => setInvGroupId(e.target.value)}
              >
                <option value="">– Ohne Startgruppe –</option>
                {groups.map((g) => (
                  <option key={g.id} value={g.id}>
                    {g.name}
                  </option>
                ))}
              </Select>
              <Button type="submit">Link erzeugen</Button>
            </form>
            {lastToken && (
              <div className="mt-3 p-2.5 rounded-lg bg-[var(--bg-subtle)] text-xs font-mono break-all">
                {typeof window !== "undefined" ? window.location.origin : ""}/einladung/
                {lastToken}
              </div>
            )}
          </Card>

          <Card>
            <h2 className="text-sm font-bold mb-3">Aktive &amp; eingelöste Einladungen</h2>
            <div className="divide-y divide-[var(--border-soft)]">
              {invitations.map((inv) => (
                <div
                  key={inv.id}
                  className="py-2.5 flex items-center justify-between gap-3 text-xs"
                >
                  <div>
                    <div className="font-bold text-sm">{inv.email}</div>
                    <div className="text-[var(--text-muted)]">
                      Rolle: {inv.assignedRole}
                      {inv.targetGroupName ? ` · Gruppe: ${inv.targetGroupName}` : ""} ·{" "}
                      {inv.acceptedAt ? "Eingelöst" : "Offen"}
                    </div>
                  </div>
                  <Button
                    size="sm"
                    variant="ghost"
                    onClick={async () => {
                      await revokeInvitationAction(inv.id);
                      router.refresh();
                    }}
                  >
                    <Trash2 className="w-3.5 h-3.5 text-[var(--danger)]" />
                  </Button>
                </div>
              ))}
            </div>
          </Card>
        </div>
      )}

      {tab === "export" && user.isAdmin && (
        <div className="space-y-5">
          <Card className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
            <div>
              <h2 className="text-base font-bold">Vollständiger JSON-Datenexport</h2>
              <p className="text-xs text-[var(--text-muted)] mt-0.5">
                Exportiert Gruppen, Gottesdienste, Termine, Wikis, Tickets und KV-Protokolle
                als JSON-Datei.
              </p>
            </div>
            <a href="/api/admin/export">
              <Button size="sm">
                <Download className="w-4 h-4" />
                <span>JSON herunterladen</span>
              </Button>
            </a>
          </Card>

          <Card>
            <h2 className="text-sm font-bold mb-3">Mail-Postausgang (Protokoll)</h2>
            {outbox.length === 0 ? (
              <p className="text-xs text-[var(--text-muted)]">
                Keine Einträge im Postausgang.
              </p>
            ) : (
              <div className="divide-y divide-[var(--border-soft)] text-xs">
                {outbox.map((m) => (
                  <div key={m.id} className="py-2.5 space-y-1">
                    <div className="flex items-center justify-between">
                      <span className="font-bold text-sm">{m.subject}</span>
                      <span className="text-[var(--text-muted)]">
                        {formatIsoTimestamp(m.createdAt)}
                      </span>
                    </div>
                    <div className="text-[var(--text-muted)]">An: {m.toEmail}</div>
                  </div>
                ))}
              </div>
            )}
          </Card>
        </div>
      )}
    </div>
  );
}
