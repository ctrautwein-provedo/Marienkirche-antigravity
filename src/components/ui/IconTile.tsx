import { clsx } from "clsx";
import type { ReactNode } from "react";

export type IconTileTone =
  | "primary"
  | "accent"
  | "gold"
  | "neutral"
  | "success"
  | "danger";

const TONE_MAP: Record<IconTileTone, string> = {
  primary: "bg-[var(--brand-primary-soft)] text-[var(--brand-primary-text)]",
  accent: "bg-[var(--brand-accent-soft)] text-[var(--brand-accent-text)]",
  gold: "bg-[var(--brand-gold-soft)] text-[var(--brand-gold-text)]",
  neutral:
    "bg-[var(--bg-subtle)] text-[var(--text-muted)] border border-[var(--border-soft)]",
  success: "bg-[var(--success-soft)] text-[var(--success)]",
  danger: "bg-[var(--danger-soft)] text-[var(--danger)]",
};

const SIZE_MAP = {
  sm: "w-8 h-8 rounded-[10px]",
  md: "w-10 h-10 rounded-xl",
  lg: "w-12 h-12 rounded-2xl",
};

export function IconTile({
  children,
  tone = "primary",
  size = "md",
  className,
}: {
  children: ReactNode;
  tone?: IconTileTone;
  size?: "sm" | "md" | "lg";
  className?: string;
}) {
  return (
    <span
      className={clsx(
        "inline-flex items-center justify-center shrink-0",
        SIZE_MAP[size],
        TONE_MAP[tone],
        className
      )}
    >
      {children}
    </span>
  );
}
