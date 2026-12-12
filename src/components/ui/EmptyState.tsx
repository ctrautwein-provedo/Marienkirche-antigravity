import type { ReactNode } from "react";

export function EmptyState({
  icon,
  title,
  description,
  action,
}: {
  icon: ReactNode;
  title: string;
  description?: string;
  action?: ReactNode;
}) {
  return (
    <div className="flex flex-col items-center justify-center text-center py-10 px-6 rounded-[14px] border border-dashed border-[var(--border-soft)] bg-[var(--bg-subtle)]/60">
      <div className="w-11 h-11 rounded-xl bg-[var(--brand-primary-soft)] text-[var(--brand-primary-text)] flex items-center justify-center mb-3">
        {icon}
      </div>
      <div className="text-sm font-semibold text-[var(--text-main)]">{title}</div>
      {description && (
        <p className="text-xs text-[var(--text-muted)] max-w-sm mt-1 leading-relaxed">
          {description}
        </p>
      )}
      {action && <div className="mt-4">{action}</div>}
    </div>
  );
}
