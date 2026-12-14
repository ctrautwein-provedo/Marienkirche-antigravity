"use client";

import { ArrowLeft, CheckCircle2, Church, Loader2 } from "lucide-react";
import Link from "next/link";
import { useState } from "react";
import { registerAction } from "@/app/actions/portal";
import { ThemeToggle } from "@/components/layout/ThemeToggle";
import { Button } from "@/components/ui/Button";
import { Card } from "@/components/ui/Card";
import { FieldLabel, Input, Textarea } from "@/components/ui/FormControls";
import { IconTile } from "@/components/ui/IconTile";
import { REGISTRATION_INTERESTS } from "@/lib/types";

export default function RegisterPage() {
  const [displayName, setDisplayName] = useState("");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [selectedInterests, setSelectedInterests] = useState<string[]>([
    "gemeindemitglied",
  ]);
  const [note, setNote] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [done, setDone] = useState(false);
  const [loading, setLoading] = useState(false);

  function toggleInterest(key: string) {
    setSelectedInterests((prev) =>
      prev.includes(key) ? prev.filter((k) => k !== key) : [...prev, key]
    );
  }

  async function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    if (loading) return;
    setError(null);
    setLoading(true);
    try {
      const res = await registerAction({
        displayName,
        email,
        password,
        selectedInterests,
        note,
      });
      if (!res.ok) {
        setError(res.error);
        return;
      }
      setDone(true);
    } catch {
      setError("Registrierung konnte nicht gesendet werden. Bitte versuchen Sie es erneut.");
    } finally {
      setLoading(false);
    }
  }

  return (
    <div className="min-h-screen flex flex-col justify-between bg-[var(--bg-canvas)] px-4 py-8 relative overflow-hidden">
      <div className="pointer-events-none absolute inset-x-0 top-0 h-56 sanctuary-hero-wash opacity-75 border-b border-[var(--border-soft)]/60" />
      <div className="relative max-w-lg w-full mx-auto flex items-center justify-between">
        <Link
          href="/login"
          className="inline-flex items-center gap-2 text-xs font-semibold text-[var(--text-muted)] hover:text-[var(--text-main)]"
        >
          <ArrowLeft className="w-3.5 h-3.5" />
          <span>Zurück zur Anmeldung</span>
        </Link>
        <ThemeToggle />
      </div>

      <main className="relative max-w-lg w-full mx-auto my-8">
        <Card padding="lg">
          <div className="flex items-center gap-3 mb-5">
            <IconTile size="md" tone="primary" className="border border-[var(--border-soft)]">
              <Church className="w-4 h-4" />
            </IconTile>
            <div>
              <h1 className="text-lg font-bold text-[var(--text-main)]">
                Zugang zum Gemeindeportal anfragen
              </h1>
              <p className="text-xs text-[var(--text-muted)]">
                Nach Prüfung durch Pfarramt oder Kirchenvorstand wird Ihr Konto freigeschaltet.
              </p>
            </div>
          </div>

          {done ? (
            <div className="py-6 text-center space-y-3">
              <CheckCircle2 className="w-10 h-10 text-[var(--success)] mx-auto" />
              <div className="text-base font-bold text-[var(--text-main)]">
                Registrierung eingegangen
              </div>
              <p className="text-sm text-[var(--text-muted)]">
                Vielen Dank, {displayName}! Bitte bestätigen Sie den Link in Ihrer
                Bestätigungs-E-Mail. Sobald Ihr Zugang zusätzlich durch das Pfarramt
                freigeschaltet wurde, können Sie sich anmelden.
              </p>
              <Link href="/login">
                <Button variant="outline">Zur Anmeldung</Button>
              </Link>
            </div>
          ) : (
            <form onSubmit={handleSubmit} className="space-y-4">
              {error && (
                <div className="px-3.5 py-2.5 rounded-xl bg-[var(--danger-soft)] text-[var(--danger)] text-xs font-medium">
                  {error}
                </div>
              )}

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                <div>
                  <FieldLabel>Name / Anzeigename *</FieldLabel>
                  <Input
                    type="text"
                    required
                    value={displayName}
                    onChange={(e) => setDisplayName(e.target.value)}
                    placeholder="Vor- und Nachname"
                    className="h-10"
                  />
                </div>
                <div>
                  <FieldLabel>E-Mail-Adresse *</FieldLabel>
                  <Input
                    type="email"
                    required
                    value={email}
                    onChange={(e) => setEmail(e.target.value)}
                    placeholder="name@beispiel.de"
                    className="h-10"
                  />
                </div>
              </div>

              <div>
                <FieldLabel>Passwort (mind. 8 Zeichen) *</FieldLabel>
                <Input
                  type="password"
                  required
                  minLength={8}
                  value={password}
                  onChange={(e) => setPassword(e.target.value)}
                  className="h-10"
                />
              </div>

              <div>
                <FieldLabel className="mb-2">
                  Was verbindet Sie mit der Marienkirchgemeinde? *
                </FieldLabel>
                <div className="space-y-1.5">
                  {REGISTRATION_INTERESTS.map((opt) => (
                    <label
                      key={opt.key}
                      className="flex items-center gap-2.5 px-3 py-2 rounded-[10px] border border-[var(--border-soft)] bg-[var(--bg-subtle)]/40 hover:border-[var(--brand-primary)]/40 cursor-pointer text-sm"
                    >
                      <input
                        type="checkbox"
                        checked={selectedInterests.includes(opt.key)}
                        onChange={() => toggleInterest(opt.key)}
                        className="rounded accent-[var(--brand-primary)]"
                      />
                      <span>{opt.label}</span>
                    </label>
                  ))}
                </div>
              </div>

              <div>
                <FieldLabel>Kurze Nachricht (optional, max. 1000 Zeichen)</FieldLabel>
                <Textarea
                  rows={3}
                  maxLength={1000}
                  value={note}
                  onChange={(e) => setNote(e.target.value)}
                  placeholder="z. B. Gruppe oder Ansprechperson in der Gemeinde…"
                />
              </div>

              <Button
                type="submit"
                disabled={loading}
                aria-busy={loading}
                className="w-full h-10"
              >
                {loading ? (
                  <>
                    <Loader2 className="w-4 h-4 animate-spin" aria-hidden="true" />
                    <span>Wird gesendet…</span>
                  </>
                ) : (
                  "Registrierung absenden"
                )}
              </Button>
            </form>
          )}
        </Card>
      </main>
      <div />
    </div>
  );
}
