"use client";

import { Laptop, Moon, Save, Sun } from "lucide-react";
import { useRouter } from "next/navigation";
import { useTheme } from "next-themes";
import { useEffect, useState } from "react";
import { updateOwnProfileAction } from "@/app/actions/portal";
import { Avatar } from "@/components/ui/Avatar";
import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Card } from "@/components/ui/Card";
import { FieldLabel, Input, Textarea } from "@/components/ui/FormControls";
import { IconTile } from "@/components/ui/IconTile";
import { PageHeader } from "@/components/ui/PageHeader";
import { UserProfile } from "@/lib/types";

export function ProfileClient({ profile }: { profile: UserProfile }) {
  const router = useRouter();
  const { theme, setTheme } = useTheme();
  const [mounted, setMounted] = useState(false);

  const [displayName, setDisplayName] = useState(profile.displayName);
  const [phoneNumber, setPhoneNumber] = useState(profile.phoneNumber ?? "");
  const [phoneVisible, setPhoneVisible] = useState(profile.phoneVisibleToMembers);
  const [bio, setBio] = useState(profile.bio ?? "");
  const [ticketEmails, setTicketEmails] = useState(
    profile.receiveTicketCommentEmails
  );
  const [saving, setSaving] = useState(false);
  const [toast, setToast] = useState<string | null>(null);

  useEffect(() => setMounted(true), []);

  async function handleSave(e: React.FormEvent) {
    e.preventDefault();
    setSaving(true);
    setToast(null);
    const res = await updateOwnProfileAction({
      displayName,
      phoneNumber,
      phoneVisibleToMembers: phoneVisible,
      bio,
      receiveTicketCommentEmails: ticketEmails,
    });
    setSaving(false);
    if (res.ok) {
      setToast("Profil erfolgreich gespeichert.");
      router.refresh();
    } else {
      setToast(res.error);
    }
  }

  return (
    <div className="space-y-6">
      <PageHeader
        overline="Konto"
        title="Mein Profil & Darstellung"
        subtitle="Persönliche Angaben, Sichtbarkeit im Mitgliederverzeichnis und Farbschema."
      />

      {toast && (
        <div className="px-4 py-3 rounded-[14px] bg-[var(--success-soft)] text-[var(--success)] text-sm font-medium">
          {toast}
        </div>
      )}

      <div className="grid grid-cols-1 lg:grid-cols-12 gap-6 items-start">
        {/* Left: Profile Form (7 cols) */}
        <Card className="lg:col-span-7">
          <div className="flex items-center gap-3.5 pb-4 mb-5 border-b border-[var(--border-soft)]">
            <Avatar name={displayName} size="lg" />
            <div>
              <div className="text-base font-bold text-[var(--text-main)]">{displayName}</div>
              <div className="text-xs text-[var(--text-muted)]">{profile.email}</div>
              <div className="flex flex-wrap gap-1 mt-1.5">
                {profile.roles.map((r) => (
                  <Badge key={r} variant="primary">
                    {r}
                  </Badge>
                ))}
              </div>
            </div>
          </div>

          <form onSubmit={handleSave} className="space-y-4">
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <div>
                <FieldLabel>Anzeigename *</FieldLabel>
                <Input
                  type="text"
                  required
                  value={displayName}
                  onChange={(e) => setDisplayName(e.target.value)}
                />
              </div>
              <div>
                <FieldLabel>Telefonnummer (optional)</FieldLabel>
                <Input
                  type="tel"
                  value={phoneNumber}
                  onChange={(e) => setPhoneNumber(e.target.value)}
                />
              </div>
            </div>

            <div>
              <FieldLabel>Kurzvorstellung / Aufgaben in der Gemeinde</FieldLabel>
              <Textarea
                rows={3}
                value={bio}
                onChange={(e) => setBio(e.target.value)}
              />
            </div>

            <div className="space-y-2.5 pt-1">
              <label className="flex items-center gap-2.5 text-sm cursor-pointer">
                <input
                  type="checkbox"
                  checked={phoneVisible}
                  onChange={(e) => setPhoneVisible(e.target.checked)}
                  className="accent-[var(--brand-primary)]"
                />
                <span>Telefonnummer für andere Gemeindemitglieder sichtbar machen</span>
              </label>
              <label className="flex items-center gap-2.5 text-sm cursor-pointer">
                <input
                  type="checkbox"
                  checked={ticketEmails}
                  onChange={(e) => setTicketEmails(e.target.checked)}
                  className="accent-[var(--brand-primary)]"
                />
                <span>E-Mail-Benachrichtigungen bei neuen Ticket-Kommentaren erhalten</span>
              </label>
            </div>

            <div className="pt-3 border-t border-[var(--border-soft)] flex justify-end">
              <Button type="submit" disabled={saving}>
                <Save className="w-4 h-4" />
                <span>{saving ? "Speichert…" : "Profil speichern"}</span>
              </Button>
            </div>
          </form>
        </Card>

        {/* Right: Theme Selector (5 cols) */}
        <Card className="lg:col-span-5">
          <h2 className="text-base font-bold mb-1">Erscheinungsbild</h2>
          <p className="text-xs text-[var(--text-muted)] mb-4">
            Wählen Sie Light Mode, Dark Mode oder die automatische System-Erkennung.
          </p>

          <div className="space-y-2.5">
            {[
              {
                key: "light",
                label: "Light Mode",
                desc: "Warmes Sanctuary-Pergament",
                icon: Sun,
                tone: "gold" as const,
              },
              {
                key: "dark",
                label: "Dark Mode",
                desc: "Ruhiges Wald-Obsidian",
                icon: Moon,
                tone: "primary" as const,
              },
              {
                key: "system",
                label: "System",
                desc: "Automatisch nach Gerät",
                icon: Laptop,
                tone: "neutral" as const,
              },
            ].map((opt) => {
              const Icon = opt.icon;
              const active = mounted && theme === opt.key;
              return (
                <button
                  key={opt.key}
                  type="button"
                  onClick={() => setTheme(opt.key)}
                  className={`w-full flex items-center gap-3 p-3.5 rounded-xl border text-left cursor-pointer transition-colors ${
                    active
                      ? "bg-[var(--brand-primary-soft)] border-[var(--brand-primary)] text-[var(--brand-primary-text)]"
                      : "bg-[var(--bg-subtle)]/50 border-[var(--border-soft)] hover:border-[var(--border-strong)]"
                  }`}
                >
                  <IconTile size="sm" tone={active ? "primary" : opt.tone}>
                    <Icon className="w-4 h-4" />
                  </IconTile>
                  <div className="flex-1">
                    <div className="text-sm font-bold text-[var(--text-main)]">
                      {opt.label}
                    </div>
                    <div className="text-xs text-[var(--text-muted)]">{opt.desc}</div>
                  </div>
                  {active && <Badge variant="primary">Aktiv</Badge>}
                </button>
              );
            })}
          </div>
        </Card>
      </div>
    </div>
  );
}
