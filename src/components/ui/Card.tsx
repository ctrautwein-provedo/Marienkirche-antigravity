import { clsx } from "clsx";
import type { ReactNode } from "react";

type CardVariant = "default" | "warm" | "hero" | "nested";

export function Card({
  children,
  warm = false,
  variant,
  interactive = false,
  className,
  padding = "md",
}: {
  children: ReactNode;
  warm?: boolean;
  variant?: CardVariant;
  interactive?: boolean;
  padding?: "none" | "sm" | "md" | "lg";
  className?: string;
}) {
  const resolvedVariant: CardVariant = variant ?? (warm ? "warm" : "default");

  const pad =
    padding === "none"
      ? ""
      : padding === "sm"
      ? "p-4"
      : padding === "lg"
      ? "p-6 sm:p-7"
      : "p-5 sm:p-6";

  const surfaceClass =
    resolvedVariant === "hero"
      ? "sanctuary-hero-wash"
      : resolvedVariant === "warm"
      ? "bg-[var(--bg-warm-tint)]"
      : resolvedVariant === "nested"
      ? "bg-[var(--bg-subtle)]"
      : "bg-[var(--bg-surface)]";

  return (
    <div
      className={clsx(
        "rounded-[14px] border border-[var(--border-soft)] transition-colors",
        surfaceClass,
        interactive && "sanctuary-card-interactive",
        pad,
        className
      )}
    >
      {children}
    </div>
  );
}
