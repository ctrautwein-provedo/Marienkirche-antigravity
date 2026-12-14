"use client";

import { ArrowRight, KeyRound, Loader2, Mail, Sparkles } from "lucide-react";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { loginAction, switchDemoAccountAction } from "@/app/actions/portal";
import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Card } from "@/components/ui/Card";
import { FieldLabel, Input } from "@/components/ui/FormControls";

export function LoginClient({
  isDemoMode,
  demoAccounts,
  nextPath,
  initialError,
  initialNotice,
}: {
  isDemoMode: boolean;
  demoAccounts: Array<{
    id: string;
    email: string;
    displayName: string;
    roleSummary: string;
  }>;
  nextPath: string;
  initialError?: string;
  initialNotice?: string;
}) {
  const router = useRouter();
  const [email, setEmail] = useState(isDemoMode ? "mitglied@kirchgemeinde.local" : "");
  const [password, setPassword] = useState(isDemoMode ? "Gemeinde2026!" : "");
  const [error, setError] = useState<string | null>(initialError ?? null);
  const [loading, setLoading] = useState(false);
  const [loadingLabel, setLoadingLabel] = useState("Wird angemeldet…");

  async function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    if (loading) return;
    setError(null);
    setLoadingLabel("Wird angemeldet…");
    setLoading(true);
    try {
      const res = await loginAction({ email, password });
      if (!res.ok) {
        setError(res.error);
        setLoading(false);
        return;
      }
      setLoadingLabel("Portal wird geladen…");
      router.push(nextPath);
      router.refresh();
    } catch {
      setError("Anmeldung fehlgeschlagen. Bitte versuchen Sie es erneut.");
      setLoading(false);
    }
  }

  async function handleQuickDemo(userId: string) {
    if (loading) return;
    setError(null);
    setLoadingLabel("Wird angemeldet…");
    setLoading(true);
    try {
      const res = await switchDemoAccountAction(userId);
      if (!res.ok) {
        setError(res.error);
        setLoading(false);
        return;
      }
      setLoadingLabel("Portal wird geladen…");
      router.push(nextPath);
      router.refresh();
    } catch {
      setError("Demo-Wechsel fehlgeschlagen. Bitte versuchen Sie es erneut.");
      setLoading(false);
    }
  }

  return (
    <div className="space-y-4">
      <Card padding="lg">
        <div className="mb-5">
          <h1 className="text-xl font-bold tracking-tight text-[var(--text-main)]">
            Willkommen im Gemeindeportal
          </h1>
          <p className="text-sm text-[var(--text-muted)] mt-1">
            Melden Sie sich an, um Dienste, Termine, Gruppen und Listen zu verwalten.
          </p>
        </div>

        {error && (
          <div className="mb-4 px-3.5 py-2.5 rounded-xl bg-[var(--danger-soft)] text-[var(--danger)] text-xs font-medium">
            {error}
          </div>
        )}

        {!error && initialNotice && (
          <div className="mb-4 px-3.5 py-2.5 rounded-xl bg-[var(--success-soft)] text-[var(--success)] text-xs font-medium">
            {initialNotice}
          </div>
        )}

        <form onSubmit={handleSubmit} className="space-y-3.5">
          <div>
            <FieldLabel>E-Mail-Adresse</FieldLabel>
            <div className="relative">
              <Mail className="w-4 h-4 text-[var(--text-muted)] absolute left-3 top-1/2 -translate-y-1/2" />
              <Input
                type="email"
                required
                disabled={loading}
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                placeholder="name@kirchgemeinde.de"
                className="h-10 pl-9"
              />
            </div>
          </div>

          <div>
            <FieldLabel>Passwort</FieldLabel>
            <div className="relative">
              <KeyRound className="w-4 h-4 text-[var(--text-muted)] absolute left-3 top-1/2 -translate-y-1/2" />
              <Input
                type="password"
                required
                disabled={loading}
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                placeholder="••••••••"
                className="h-10 pl-9"
              />
            </div>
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
                <span>{loadingLabel}</span>
              </>
            ) : (
              <>
                <span>Anmelden</span>
                <ArrowRight className="w-4 h-4" />
              </>
            )}
          </Button>
        </form>
      </Card>

      {isDemoMode && (
        <Card variant="warm" padding="md">
          <div className="flex items-center justify-between gap-2 mb-3">
            <div className="flex items-center gap-2 text-xs font-bold text-[var(--text-main)]">
              <Sparkles className="w-3.5 h-3.5 text-[var(--brand-gold)]" />
              <span>Demo-Schnellzugang (Passwort: Gemeinde2026!)</span>
            </div>
            <Badge variant="gold">Lokal</Badge>
          </div>
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-1.5">
            {demoAccounts.map((acc) => (
              <button
                key={acc.id}
                type="button"
                disabled={loading}
                onClick={() => handleQuickDemo(acc.id)}
                className="text-left px-3 py-2 rounded-lg bg-[var(--bg-surface)] border border-[var(--border-soft)] hover:border-[var(--brand-primary)] transition-colors cursor-pointer"
              >
                <div className="text-xs font-semibold text-[var(--text-main)] truncate">
                  {acc.displayName}
                </div>
                <div className="text-[11px] text-[var(--text-muted)] truncate">
                  {acc.roleSummary}
                </div>
              </button>
            ))}
          </div>
        </Card>
      )}
    </div>
  );
}
