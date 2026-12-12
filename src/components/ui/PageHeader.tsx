import { ArrowLeft } from "lucide-react";
import Link from "next/link";
import type { ReactNode } from "react";

export function PageHeader({
  overline,
  title,
  subtitle,
  actions,
  backHref,
  backLabel,
}: {
  overline?: string;
  title: string;
  subtitle?: string;
  actions?: ReactNode;
  backHref?: string;
  backLabel?: string;
}) {
  return (
    <div className="space-y-2">
      {backHref && (
        <Link
          href={backHref}
          className="inline-flex items-center gap-1.5 text-xs font-semibold text-[var(--text-muted)] hover:text-[var(--brand-primary-text)] transition-colors"
        >
          <ArrowLeft className="w-3.5 h-3.5" />
          <span>{backLabel ?? "Zurück"}</span>
        </Link>
      )}
      <div className="flex flex-col sm:flex-row sm:items-end justify-between gap-4">
        <div className="min-w-0">
          {overline && (
            <div className="text-[11px] font-semibold uppercase tracking-[0.08em] text-[var(--brand-primary-text)] mb-1">
              {overline}
            </div>
          )}
          <h1 className="text-2xl sm:text-[32px] sm:leading-[1.18] font-bold tracking-[-0.015em] text-[var(--text-main)]">
            {title}
          </h1>
          {subtitle && (
            <p className="text-sm sm:text-[15px] text-[var(--text-muted)] mt-1 leading-relaxed">
              {subtitle}
            </p>
          )}
        </div>
        {actions && (
          <div className="flex flex-wrap items-center gap-2 shrink-0">{actions}</div>
        )}
      </div>
    </div>
  );
}
