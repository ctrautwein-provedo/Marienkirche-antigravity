import { Church } from "lucide-react";
import Link from "next/link";
import { InviteAcceptClient } from "@/components/auth/InviteAcceptClient";
import { ThemeToggle } from "@/components/layout/ThemeToggle";
import { Badge } from "@/components/ui/Badge";
import { Card } from "@/components/ui/Card";
import { IconTile } from "@/components/ui/IconTile";
import { getParishStore } from "@/lib/data";

export const dynamic = "force-dynamic";

export default async function InvitationPage({
  params,
}: {
  params: Promise<{ token: string }>;
}) {
  const { token } = await params;
  const store = getParishStore();
  const inv = await store.getInvitationByToken(token);

  const isExpired = inv ? new Date(inv.expiresAt) < new Date() : false;
  const isInvalid = !inv || Boolean(inv.acceptedAt) || isExpired;

  return (
    <div className="min-h-screen flex flex-col justify-between bg-[var(--bg-canvas)] px-4 py-8 relative overflow-hidden">
      <div className="pointer-events-none absolute inset-x-0 top-0 h-56 sanctuary-hero-wash opacity-75 border-b border-[var(--border-soft)]/60" />
      <div className="relative max-w-md w-full mx-auto flex items-center justify-between">
        <div className="flex items-center gap-2.5">
          <IconTile size="sm" tone="primary" className="border border-[var(--border-soft)]">
            <Church className="w-4 h-4" />
          </IconTile>
          <span className="font-bold text-sm">Marienkirche Portal</span>
        </div>
        <ThemeToggle />
      </div>

      <main className="relative max-w-md w-full mx-auto my-8">
        <Card padding="lg">
          {isInvalid ? (
            <div className="text-center space-y-3 py-4">
              <Badge variant="danger">Einladung ungültig</Badge>
              <h1 className="text-lg font-bold">
                Dieser Einladungslink ist leider nicht mehr gültig.
              </h1>
              <p className="text-sm text-[var(--text-muted)]">
                Möglicherweise wurde er bereits eingelöst oder ist abgelaufen.
              </p>
              <Link
                href="/login"
                className="inline-block text-sm font-semibold text-[var(--brand-primary-text)] hover:underline"
              >
                Zur Anmeldung →
              </Link>
            </div>
          ) : (
            <InviteAcceptClient invitation={inv} />
          )}
        </Card>
      </main>
      <div />
    </div>
  );
}
