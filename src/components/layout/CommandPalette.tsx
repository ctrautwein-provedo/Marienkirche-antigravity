"use client";

import {
  BookOpen,
  Calendar,
  Church,
  Compass,
  Download,
  HandHeart,
  Home,
  MessageSquare,
  Moon,
  Search,
  Shield,
  Sun,
  Ticket,
  Users,
  X,
} from "lucide-react";
import { useRouter } from "next/navigation";
import { useTheme } from "next-themes";
import { useEffect, useMemo, useState } from "react";
import { IconTile } from "@/components/ui/IconTile";
import { CurrentUserContext } from "@/lib/types";

export interface SearchableItem {
  id: string;
  label: string;
  subtitle?: string;
  href: string;
  group: "Navigation" | "Gruppen" | "Wiki & Listen" | "Mitglieder";
}

export function CommandPalette({
  open,
  onClose,
  user,
  items,
}: {
  open: boolean;
  onClose: () => void;
  user: CurrentUserContext;
  items: SearchableItem[];
}) {
  const router = useRouter();
  const { resolvedTheme, setTheme } = useTheme();
  const [query, setQuery] = useState("");

  useEffect(() => {
    if (open) setQuery("");
  }, [open]);

  useEffect(() => {
    const onKeyDown = (e: KeyboardEvent) => {
      if ((e.metaKey || e.ctrlKey) && e.key.toLowerCase() === "k") {
        e.preventDefault();
        if (open) onClose();
      }
      if (e.key === "Escape" && open) {
        onClose();
      }
    };
    window.addEventListener("keydown", onKeyDown);
    return () => window.removeEventListener("keydown", onKeyDown);
  }, [open, onClose]);

  const baseNav = useMemo<SearchableItem[]>(() => {
    const nav: SearchableItem[] = [
      { id: "nav-home", label: "Mein Gemeindeleben (Übersicht)", subtitle: "Übersicht", href: "/", group: "Navigation" },
      { id: "nav-gd", label: "Gottesdienste", subtitle: "Liturgischer Plan", href: "/gottesdienste", group: "Navigation" },
      { id: "nav-cal", label: "Termine", subtitle: "Termine", href: "/kalender", group: "Navigation" },
      { id: "nav-grp", label: "Gruppen & Kreise", subtitle: "Gemeindeleben", href: "/gruppen", group: "Navigation" },
      { id: "nav-mem", label: "Mitglieder", subtitle: "Gemeindeleben", href: "/mitglieder", group: "Navigation" },
      { id: "nav-chat", label: "Chat", subtitle: "Gemeindeleben", href: "/chat", group: "Navigation" },
      { id: "nav-wiki", label: "Wiki", subtitle: "Gemeindeleben", href: "/wiki", group: "Navigation" },
      { id: "nav-help-list", label: "Mithelfen", subtitle: "Gemeindeleben", href: "/mithelfen", group: "Navigation" },
      { id: "nav-tickets", label: "Aufgaben & Tickets", subtitle: "Gemeindeleben", href: "/tickets", group: "Navigation" },
      { id: "nav-profile", label: "Mein Profil & Datenschutz", subtitle: "Konto", href: "/profil", group: "Navigation" },
      { id: "nav-help", label: "Einführung & Hilfe", subtitle: "Hilfe", href: "/hilfe", group: "Navigation" },
    ];
    if (user.canAccessKirchenvorstand) {
      nav.push({
        id: "nav-kv",
        label: "Kirchenvorstand (Sitzungen & Protokolle)",
        subtitle: "Leitung",
        href: "/kirchenvorstand",
        group: "Navigation",
      });
    }
    if (user.canApproveRegistrations || user.isAdmin) {
      nav.push({
        id: "nav-admin",
        label: "Verwaltung (Freischaltungen, Rollen, Einladungen)",
        subtitle: "Leitung",
        href: "/verwaltung",
        group: "Navigation",
      });
    }
    return nav;
  }, [user]);

  const filtered = useMemo(() => {
    const q = query.trim().toLowerCase();
    const all = [...baseNav, ...items];
    if (!q) return all.slice(0, 14);
    return all
      .filter(
        (i) =>
          i.label.toLowerCase().includes(q) ||
          (i.subtitle && i.subtitle.toLowerCase().includes(q))
      )
      .slice(0, 16);
  }, [query, baseNav, items]);

  if (!open) return null;

  const iconFor = (item: SearchableItem) => {
    if (item.href === "/") return <Home className="w-4 h-4" />;
    if (item.href.startsWith("/gottesdienste")) return <Church className="w-4 h-4" />;
    if (item.href.startsWith("/kalender")) return <Calendar className="w-4 h-4" />;
    if (item.href.startsWith("/gruppen")) return <Users className="w-4 h-4" />;
    if (item.href.startsWith("/mitglieder")) return <Users className="w-4 h-4" />;
    if (item.href.startsWith("/chat")) return <MessageSquare className="w-4 h-4" />;
    if (item.href.startsWith("/wiki")) return <BookOpen className="w-4 h-4" />;
    if (item.href.startsWith("/mithelfen")) return <HandHeart className="w-4 h-4" />;
    if (item.href.startsWith("/tickets")) return <Ticket className="w-4 h-4" />;
    if (item.href.startsWith("/kirchenvorstand") || item.href.startsWith("/verwaltung"))
      return <Shield className="w-4 h-4" />;
    return <Compass className="w-4 h-4" />;
  };

  return (
    <div
      className="fixed inset-0 z-50 flex items-start justify-center pt-[12vh] px-4 bg-black/50 backdrop-blur-[2px]"
      onClick={onClose}
      role="dialog"
      aria-modal="true"
      aria-label="Schnellsuche"
    >
      <div
        className="w-full max-w-xl rounded-2xl bg-[var(--bg-surface)] border border-[var(--border-soft)] shadow-2xl overflow-hidden"
        onClick={(e) => e.stopPropagation()}
      >
        <div className="flex items-center gap-3 px-4 py-3 border-b border-[var(--border-soft)]">
          <Search className="w-4 h-4 text-[var(--text-muted)]" />
          <input
            type="text"
            autoFocus
            value={query}
            onChange={(e) => setQuery(e.target.value)}
            placeholder="Suche nach Bereichen, Gruppen, Listen oder Mitgliedern…"
            className="flex-1 bg-transparent text-sm text-[var(--text-main)] placeholder:text-[var(--text-muted)] focus:outline-none"
          />
          <button
            type="button"
            onClick={onClose}
            className="w-7 h-7 rounded-md flex items-center justify-center text-[var(--text-muted)] hover:bg-[var(--bg-subtle)] cursor-pointer"
          >
            <X className="w-4 h-4" />
          </button>
        </div>

        <div className="max-h-[55vh] overflow-y-auto p-2 space-y-1">
          {filtered.length === 0 ? (
            <div className="py-8 text-center text-sm text-[var(--text-muted)]">
              Keine passenden Einträge gefunden.
            </div>
          ) : (
            filtered.map((item) => (
              <button
                key={item.id}
                type="button"
                onClick={() => {
                  onClose();
                  router.push(item.href);
                }}
                className="w-full flex items-center justify-between gap-3 px-3 py-2.5 rounded-xl text-left hover:bg-[var(--bg-subtle)] transition-colors cursor-pointer"
              >
                <span className="flex items-center gap-3 min-w-0">
                  <IconTile size="sm" tone="primary">
                    {iconFor(item)}
                  </IconTile>
                  <span className="truncate text-sm font-medium text-[var(--text-main)]">
                    {item.label}
                  </span>
                </span>
                <span className="text-[11px] font-medium text-[var(--text-muted)] shrink-0">
                  {item.subtitle ?? item.group}
                </span>
              </button>
            ))
          )}
        </div>

        <div className="flex flex-wrap items-center justify-between gap-2 px-4 py-2.5 bg-[var(--bg-subtle)]/60 border-t border-[var(--border-soft)] text-xs text-[var(--text-muted)]">
          <div className="flex items-center gap-2">
            <button
              type="button"
              onClick={() => {
                setTheme(resolvedTheme === "dark" ? "light" : "dark");
                onClose();
              }}
              className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-md bg-[var(--bg-surface)] border border-[var(--border-soft)] hover:border-[var(--brand-primary)] text-[var(--text-main)] cursor-pointer"
            >
              {resolvedTheme === "dark" ? (
                <Sun className="w-3.5 h-3.5" />
              ) : (
                <Moon className="w-3.5 h-3.5" />
              )}
              <span>{resolvedTheme === "dark" ? "Light Mode" : "Dark Mode"}</span>
            </button>
            <a
              href="/api/kalender/export.ics"
              onClick={onClose}
              className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-md bg-[var(--bg-surface)] border border-[var(--border-soft)] hover:border-[var(--brand-primary)] text-[var(--text-main)]"
            >
              <Download className="w-3.5 h-3.5" />
              <span>Kalender .ics</span>
            </a>
          </div>
          <span>Esc zum Schließen</span>
        </div>
      </div>
    </div>
  );
}
