export function getInitials(name: string): string {
  const parts = name.trim().split(/\s+/).filter(Boolean);
  if (parts.length === 0) return "M";
  if (parts.length === 1) return parts[0][0].toUpperCase();
  return `${parts[0][0]}${parts[parts.length - 1][0]}`.toUpperCase();
}

export function Avatar({
  name,
  size = "md",
  tone = "primary",
}: {
  name: string;
  size?: "sm" | "md" | "lg";
  tone?: "primary" | "accent" | "subtle";
}) {
  const sizeClass =
    size === "sm"
      ? "w-7 h-7 text-[11px]"
      : size === "lg"
      ? "w-11 h-11 text-sm"
      : "w-9 h-9 text-xs";

  const toneClass =
    tone === "accent"
      ? "bg-[var(--brand-accent-soft)] text-[var(--brand-accent-text)]"
      : tone === "subtle"
      ? "bg-[var(--bg-subtle)] text-[var(--text-main)] border border-[var(--border-soft)]"
      : "bg-[var(--brand-primary)] text-white";

  return (
    <span
      className={`inline-flex items-center justify-center rounded-full font-bold shrink-0 ${sizeClass} ${toneClass}`}
      aria-hidden="true"
    >
      {getInitials(name)}
    </span>
  );
}
