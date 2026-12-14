export default function PortalLoading() {
  return (
    <div className="space-y-7 animate-pulse" aria-busy="true" aria-label="Inhalt wird geladen">
      {/* Header skeleton */}
      <div className="space-y-3">
        <div className="h-3 w-44 rounded-full bg-[var(--bg-subtle)]" />
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
          <div className="space-y-2">
            <div className="h-7 w-64 rounded-lg bg-[var(--bg-subtle)]" />
            <div className="h-4 w-96 max-w-full rounded-lg bg-[var(--bg-subtle)]" />
          </div>
          <div className="flex items-center gap-2">
            <div className="h-9 w-28 rounded-[10px] bg-[var(--bg-subtle)]" />
            <div className="h-9 w-36 rounded-[10px] bg-[var(--bg-subtle)]" />
          </div>
        </div>
      </div>

      {/* Asymmetric sanctuary 2-column grid skeleton */}
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-6">
        <div className="lg:col-span-8 space-y-6">
          <div className="rounded-[14px] border border-[var(--border-soft)] bg-[var(--bg-surface)] p-6 space-y-4">
            <div className="h-5 w-36 rounded-full bg-[var(--bg-subtle)]" />
            <div className="h-6 w-80 max-w-full rounded-lg bg-[var(--bg-subtle)]" />
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3 pt-2">
              <div className="h-14 rounded-xl bg-[var(--bg-subtle)]" />
              <div className="h-14 rounded-xl bg-[var(--bg-subtle)]" />
            </div>
          </div>

          <div className="rounded-[14px] border border-[var(--border-soft)] bg-[var(--bg-surface)] p-6 space-y-3">
            <div className="h-5 w-48 rounded-lg bg-[var(--bg-subtle)]" />
            <div className="h-12 rounded-xl bg-[var(--bg-subtle)]" />
            <div className="h-12 rounded-xl bg-[var(--bg-subtle)]" />
            <div className="h-12 rounded-xl bg-[var(--bg-subtle)]" />
          </div>
        </div>

        <div className="lg:col-span-4 space-y-6">
          <div className="rounded-[14px] border border-[var(--border-soft)] bg-[var(--bg-surface)] p-6 space-y-3">
            <div className="h-5 w-40 rounded-lg bg-[var(--bg-subtle)]" />
            <div className="h-12 rounded-xl bg-[var(--bg-subtle)]" />
            <div className="h-12 rounded-xl bg-[var(--bg-subtle)]" />
            <div className="h-12 rounded-xl bg-[var(--bg-subtle)]" />
          </div>
          <div className="rounded-[14px] border border-[var(--border-soft)] bg-[var(--bg-surface)] p-6 space-y-3">
            <div className="h-5 w-36 rounded-lg bg-[var(--bg-subtle)]" />
            <div className="h-14 rounded-xl bg-[var(--bg-subtle)]" />
            <div className="h-14 rounded-xl bg-[var(--bg-subtle)]" />
          </div>
        </div>
      </div>
    </div>
  );
}
