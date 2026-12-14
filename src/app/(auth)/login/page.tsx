import { Church } from "lucide-react";
import Link from "next/link";
import { redirect } from "next/navigation";
import { LoginClient } from "@/components/auth/LoginClient";
import { ThemeToggle } from "@/components/layout/ThemeToggle";
import { IconTile } from "@/components/ui/IconTile";
import { getParishStore } from "@/lib/data";
import { DEMO_ACCOUNTS } from "@/lib/data/demo-seed";
import { getParishBranding, isSupabaseConfigured } from "@/lib/supabase/config";

export const dynamic = "force-dynamic";

export default async function LoginPage({
  searchParams,
}: {
  searchParams: Promise<{ next?: string; error?: string; status?: string }>;
}) {
  const store = getParishStore();
  const user = await store.getCurrentUser();
  if (user) {
    redirect("/");
  }

  const sp = await searchParams;
  const branding = getParishBranding();
  const isDemo = !isSupabaseConfigured();

  return (
    <div className="min-h-screen flex flex-col justify-between bg-[var(--bg-canvas)] px-4 py-8 relative overflow-hidden">
      <div className="pointer-events-none absolute inset-x-0 top-0 h-56 sanctuary-hero-wash opacity-75 border-b border-[var(--border-soft)]/60" />
      <div className="relative max-w-md w-full mx-auto flex items-center justify-between">
        <div className="flex items-center gap-2.5">
          <IconTile size="sm" tone="primary" className="w-9 h-9 border border-[var(--border-soft)]">
            <Church className="w-4 h-4" />
          </IconTile>
          <div>
            <div className="text-sm font-bold text-[var(--text-main)]">
              Marienkirche Portal
            </div>
            <div className="text-[11px] text-[var(--text-muted)]">{branding.name}</div>
          </div>
        </div>
        <ThemeToggle />
      </div>

      <main className="relative max-w-md w-full mx-auto my-8">
        <LoginClient
          isDemoMode={isDemo}
          demoAccounts={DEMO_ACCOUNTS}
          nextPath={sp.next && sp.next.startsWith("/") ? sp.next : "/"}
          initialError={
            sp.error === "auth"
              ? "Anmeldung konnte nicht abgeschlossen werden."
              : undefined
          }
          initialNotice={
            sp.status === "confirmed_pending"
              ? "Ihre E-Mail-Adresse wurde bestätigt. Sobald Ihr Zugang durch das Pfarramt freigeschaltet wurde, können Sie sich anmelden."
              : undefined
          }
        />
        <p className="text-center text-xs text-[var(--text-muted)] mt-5">
          Noch keinen Zugang?{" "}
          <Link
            href="/registrieren"
            className="font-semibold text-[var(--brand-primary-text)] hover:underline"
          >
            Registrierung anfragen
          </Link>
        </p>
      </main>

      <footer className="relative text-center text-xs text-[var(--text-muted)]">
        {branding.subtitle}
      </footer>
    </div>
  );
}
