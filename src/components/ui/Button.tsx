import { clsx } from "clsx";
import type { ButtonHTMLAttributes, ReactNode } from "react";

type ButtonVariant = "primary" | "soft" | "outline" | "ghost" | "danger";
type ButtonSize = "sm" | "md" | "lg";

interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: ButtonVariant;
  size?: ButtonSize;
  children: ReactNode;
}

const VARIANT_MAP: Record<ButtonVariant, string> = {
  primary:
    "bg-[var(--brand-primary)] text-white hover:bg-[var(--brand-primary-hover)] shadow-xs",
  soft:
    "bg-[var(--brand-primary-soft)] text-[var(--brand-primary-text)] hover:bg-[var(--brand-primary-fixed)]",
  outline:
    "bg-[var(--bg-surface)] text-[var(--text-main)] border border-[var(--border-soft)] hover:border-[var(--border-strong)] hover:bg-[var(--bg-subtle)]",
  ghost:
    "bg-transparent text-[var(--text-muted)] hover:text-[var(--text-main)] hover:bg-[var(--bg-subtle)]",
  danger:
    "bg-[var(--danger)] text-white hover:opacity-90",
};

const SIZE_MAP: Record<ButtonSize, string> = {
  sm: "h-8 px-3 text-xs rounded-[10px] gap-1.5",
  md: "h-9.5 px-4 text-sm rounded-[10px] gap-2",
  lg: "h-11 px-5 text-sm rounded-[10px] gap-2",
};

export function Button({
  variant = "primary",
  size = "md",
  className,
  children,
  ...props
}: ButtonProps) {
  return (
    <button
      {...props}
      className={clsx(
        "inline-flex items-center justify-center font-semibold transition-all duration-150 cursor-pointer disabled:opacity-50 disabled:cursor-not-allowed whitespace-nowrap",
        VARIANT_MAP[variant],
        SIZE_MAP[size],
        className
      )}
    >
      {children}
    </button>
  );
}
