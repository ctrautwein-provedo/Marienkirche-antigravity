import { clsx } from "clsx";
import type { ReactNode } from "react";

type BadgeVariant = "neutral" | "primary" | "accent" | "gold" | "success" | "danger";

const VARIANT_CLASSES: Record<BadgeVariant, string> = {
  neutral:
    "bg-[var(--bg-subtle)] text-[var(--text-muted)] border border-[var(--border-soft)]",
  primary:
    "bg-[var(--brand-primary-soft)] text-[var(--brand-primary-text)] border border-transparent",
  accent:
    "bg-[var(--brand-accent-soft)] text-[var(--brand-accent-text)] border border-transparent",
  gold: "bg-[var(--brand-gold-soft)] text-[var(--brand-gold-text)] border border-transparent",
  success:
    "bg-[var(--success-soft)] text-[var(--success)] border border-transparent",
  danger:
    "bg-[var(--danger-soft)] text-[var(--danger)] border border-transparent",
};

export function Badge({
  children,
  variant = "neutral",
  className,
}: {
  children: ReactNode;
  variant?: BadgeVariant;
  className?: string;
}) {
  return (
    <span
      className={clsx(
        "inline-flex items-center gap-1.5 rounded-full px-2.5 py-0.5 text-xs font-semibold leading-5 whitespace-nowrap",
        VARIANT_CLASSES[variant],
        className
      )}
    >
      {children}
    </span>
  );
}
