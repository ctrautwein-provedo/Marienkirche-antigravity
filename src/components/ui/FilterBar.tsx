import { clsx } from "clsx";
import type { ReactNode } from "react";

export function FilterBar({
  children,
  className,
}: {
  children: ReactNode;
  className?: string;
}) {
  return (
    <div
      className={clsx(
        "rounded-[14px] bg-[var(--bg-surface)] border border-[var(--border-soft)] p-2.5 sm:p-3 flex flex-wrap items-center justify-between gap-2.5",
        className
      )}
    >
      {children}
    </div>
  );
}

export function SegmentedControl<T extends string>({
  value,
  onChange,
  options,
  className,
}: {
  value: T;
  onChange: (next: T) => void;
  options: Array<{ value: T; label: string; icon?: ReactNode; count?: number }>;
  className?: string;
}) {
  return (
    <div
      className={clsx(
        "inline-flex flex-wrap items-center gap-1 rounded-[10px] bg-[var(--bg-subtle)] p-1 border border-[var(--border-soft)]",
        className
      )}
    >
      {options.map((opt) => {
        const active = opt.value === value;
        return (
          <button
            key={opt.value}
            type="button"
            onClick={() => onChange(opt.value)}
            className={clsx(
              "inline-flex items-center gap-1.5 px-3 py-1.5 rounded-[8px] text-xs font-semibold transition-all cursor-pointer whitespace-nowrap",
              active
                ? "bg-[var(--bg-surface)] text-[var(--text-main)] shadow-xs border border-[var(--border-soft)]"
                : "text-[var(--text-muted)] hover:text-[var(--text-main)]"
            )}
          >
            {opt.icon}
            <span>{opt.label}</span>
            {opt.count !== undefined && (
              <span
                className={clsx(
                  "px-1.5 py-0.2 rounded-full text-[10px] font-bold",
                  active
                    ? "bg-[var(--brand-primary-soft)] text-[var(--brand-primary-text)]"
                    : "bg-[var(--bg-surface)] text-[var(--text-muted)]"
                )}
              >
                {opt.count}
              </span>
            )}
          </button>
        );
      })}
    </div>
  );
}
