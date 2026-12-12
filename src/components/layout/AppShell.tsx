"use client";

import { clsx } from "clsx";
import {
  BookOpen,
  Calendar,
  CalendarDays,
  ChevronDown,
  Church,
  HandHeart,
  HelpCircle,
  LayoutGrid,
  LogOut,
  MessageSquare,
  Search,
  Shield,
  Ticket,
  UserCheck,
  Users,
} from "lucide-react";
import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useEffect, useMemo, useState, type ReactNode } from "react";
import { logoutAction, switchDemoAccountAction } from "@/app/actions/portal";
import { CommandPalette, SearchableItem } from "@/components/layout/CommandPalette";
import { ThemeToggle } from "@/components/layout/ThemeToggle";
import { Avatar } from "@/components/ui/Avatar";
import { DEMO_ACCOUNTS } from "@/lib/data/demo-seed";
import { CurrentUserContext } from "@/lib/types";

type WorkspaceKey = "overview" | "liturgy" | "calendar" | "community" | "leadership";

function detectWorkspace(pathname: string): WorkspaceKey {
  if (pathname.startsWith("/gottesdienste")) {
    return "liturgy";
  }
  if (pathname.startsWith("/kalender")) {
    return "calendar";
  }
  if (
    pathname.startsWith("/gruppen") ||
    pathname.startsWith("/mitglieder") ||
    pathname.startsWith("/chat") ||
    pathname.startsWith("/wiki") ||
    pathname.startsWith("/mithelfen") ||
    pathname.startsWith("/tickets")
  ) {
    return "community";
  }
  if (pathname.startsWith("/kirchenvorstand") || pathname.startsWith("/verwaltung")) {
    return "leadership";
  }
  return "overview";
}

export function AppShell({
  user,
  unreadChatCount,
  pendingRegistrationsCount,
  isDemoMode,
  searchItems,
  children,
}: {
  user: CurrentUserContext;
  unreadChatCount: number;
  pendingRegistrationsCount: number;
  isDemoMode: boolean;
  searchItems: SearchableItem[];
  children: ReactNode;
}) {
  const pathname = usePathname();
  const router = useRouter();
  const [paletteOpen, setPaletteOpen] = useState(false);
  const [userMenuOpen, setUserMenuOpen] = useState(false);

  const activeWorkspace = detectWorkspace(pathname);
  const showLeadership =
    user.canAccessKirchenvorstand || user.canApproveRegistrations || user.isAdmin;

  const leadershipHref = user.canAccessKirchenvorstand
    ? "/kirchenvorstand"
    : "/verwaltung";

  useEffect(() => {
    const onKeyDown = (e: KeyboardEvent) => {
      if ((e.metaKey || e.ctrlKey) && e.key.toLowerCase() === "k") {
        e.preventDefault();
        setPaletteOpen((prev) => !prev);
      }
    };
    window.addEventListener("keydown", onKeyDown);
    return () => window.removeEventListener("keydown", onKeyDown);
  }, []);

  useEffect(() => {
    setUserMenuOpen(false);
  }, [pathname]);

  const workspaces = useMemo(() => {
    const base: Array<{
      key: WorkspaceKey;
      label: string;
      mobileLabel: string;
      href: string;
      badge?: number;
    }> = [
      { key: "overview", label: "Übersicht", mobileLabel: "Übersicht", href: "/" },
      {
        key: "liturgy",
        label: "Liturgischer Plan",
        mobileLabel: "Liturgie",
        href: "/gottesdienste",
      },
      {
        key: "calendar",
        label: "Termine",
        mobileLabel: "Termine",
        href: "/kalender",
      },
      {
        key: "community",
        label: "Gemeindeleben",
        mobileLabel: "Gemeinde",
        href: "/gruppen",
        badge: unreadChatCount > 0 ? unreadChatCount : undefined,
      },
    ];
    if (showLeadership) {
      base.push({
        key: "leadership",
        label: "Leitung",
        mobileLabel: "Leitung",
        href: leadershipHref,
        badge: pendingRegistrationsCount > 0 ? pendingRegistrationsCount : undefined,
      });
    }
    return base;
  }, [showLeadership, leadershipHref, unreadChatCount, pendingRegistrationsCount]);

  const subTabs = useMemo(() => {
    if (activeWorkspace === "liturgy") {
      return [
        { label: "Gottesdienste", href: "/gottesdienste", icon: Church },
      ];
    }
    if (activeWorkspace === "calendar") {
      return [
        { label: "Termine", href: "/kalender", icon: CalendarDays },
      ];
    }
    if (activeWorkspace === "community") {
      return [
        { label: "Gruppen & Kreise", href: "/gruppen", icon: Users },
        { label: "Mitglieder", href: "/mitglieder", icon: UserCheck },
        {
          label: "Chat",
          href: "/chat",
          icon: MessageSquare,
          badge: unreadChatCount > 0 ? unreadChatCount : undefined,
        },
        { label: "Wiki", href: "/wiki", icon: BookOpen },
        { label: "Mithelfen", href: "/mithelfen", icon: HandHeart },
        { label: "Aufgaben & Tickets", href: "/tickets", icon: Ticket },
      ];
    }
    if (activeWorkspace === "leadership" && showLeadership) {
      const items = [];
      if (user.canAccessKirchenvorstand) {
        items.push({
          label: "Kirchenvorstand",
          href: "/kirchenvorstand",
          icon: Shield,
        });
      }
      if (user.canApproveRegistrations || user.isAdmin) {
        items.push({
          label: "Verwaltung",
          href: "/verwaltung",
          icon: UserCheck,
          badge: pendingRegistrationsCount > 0 ? pendingRegistrationsCount : undefined,
        });
      }
      return items;
    }
    return [];
  }, [
    activeWorkspace,
    showLeadership,
    user.canAccessKirchenvorstand,
    user.canApproveRegistrations,
    user.isAdmin,
    unreadChatCount,
    pendingRegistrationsCount,
  ]);

  const roleLabel = user.isAdmin
    ? "Admin"
    : user.canAccessKirchenvorstand
    ? "Kirchenvorstand"
    : user.canPlanWorship
    ? "GD-Planer"
    : user.isMitarbeiter
    ? "Mitarbeiter"
    : "Gemeindemitglied";

  return (
    <div className="min-h-screen flex flex-col bg-[var(--bg-canvas)] text-[var(--text-main)]">
      {/* Fixed 64px Top Workspace Navigation Bar — ZERO sidebars, ZERO scrollbars */}
      <header className="sticky top-0 z-40 h-16 bg-[var(--bg-surface)] border-b border-[var(--border-soft)]">
        <div className="max-w-[1200px] mx-auto h-full px-4 sm:px-6 flex items-center justify-between gap-4">
          {/* Left: Sanctuary Brand */}
          <Link href="/" className="flex items-center gap-2.5 shrink-0 group">
            <span className="w-8 h-8 rounded-[10px] bg-[var(--brand-primary-soft)] flex items-center justify-center text-[var(--brand-primary-text)] border border-[var(--border-soft)]">
              <Church className="w-4 h-4" />
            </span>
            <span className="font-bold text-[15px] sm:text-base tracking-[-0.01em] text-[var(--text-main)]">
              Marienkirche Portal
            </span>
          </Link>

          {/* Center: 5 Top-Level Workspace Tabs (Desktop) */}
          <nav
            aria-label="Hauptbereiche"
            className="hidden md:flex items-center gap-6 h-full"
          >
            {workspaces.map((ws) => {
              const isActive = activeWorkspace === ws.key;
              return (
                <Link
                  key={ws.key}
                  href={ws.href}
                  className={clsx(
                    "relative h-full inline-flex items-center gap-1.5 text-sm font-semibold transition-colors whitespace-nowrap",
                    isActive
                      ? "text-[var(--brand-primary-text)]"
                      : "text-[var(--text-muted)] hover:text-[var(--text-main)]"
                  )}
                >
                  <span>{ws.label}</span>
                  {ws.badge !== undefined && (
                    <span className="inline-flex items-center justify-center min-w-[18px] h-[18px] px-1.5 rounded-full text-[11px] font-bold bg-[var(--brand-accent-soft)] text-[var(--brand-accent-text)]">
                      {ws.badge}
                    </span>
                  )}
                  {isActive && (
                    <span className="absolute bottom-0 left-0 right-0 h-[2px] rounded-full bg-[var(--brand-primary)]" />
                  )}
                </Link>
              );
            })}
          </nav>

          {/* Right: Search ⌘K, Theme Toggle, Help, User Avatar */}
          <div className="flex items-center gap-1.5 sm:gap-2">
            <button
              type="button"
              onClick={() => setPaletteOpen(true)}
              aria-label="Schnellsuche öffnen"
              className="flex items-center gap-2 h-9 px-2.5 sm:px-3 rounded-full bg-[var(--bg-subtle)] border border-[var(--border-soft)] text-[var(--text-muted)] hover:text-[var(--text-main)] hover:border-[var(--border-strong)] transition-colors cursor-pointer"
            >
              <Search className="w-3.5 h-3.5" />
              <span className="hidden sm:inline text-xs font-medium">Suchen</span>
              <kbd className="hidden lg:inline-block text-[10px] font-semibold px-1.5 py-0.5 rounded bg-[var(--bg-surface)] border border-[var(--border-soft)]">
                ⌘K
              </kbd>
            </button>

            <ThemeToggle />

            <Link
              href="/hilfe"
              title="Einführung & Hilfe"
              aria-label="Einführung & Hilfe"
              className={clsx(
                "hidden sm:flex w-9 h-9 rounded-[10px] items-center justify-center transition-colors",
                pathname.startsWith("/hilfe")
                  ? "bg-[var(--brand-primary-soft)] text-[var(--brand-primary-text)]"
                  : "text-[var(--text-muted)] hover:text-[var(--brand-primary-text)] hover:bg-[var(--bg-subtle)]"
              )}
            >
              <HelpCircle className="w-4 h-4" />
            </Link>

            {/* User Avatar Menu */}
            <div className="relative">
              <button
                type="button"
                onClick={() => setUserMenuOpen((v) => !v)}
                aria-expanded={userMenuOpen}
                aria-label="Benutzermenü"
                className="flex items-center gap-1.5 pl-1 pr-1.5 py-1 rounded-full hover:bg-[var(--bg-subtle)] transition-colors cursor-pointer"
              >
                <Avatar name={user.displayName} size="md" />
                <ChevronDown className="w-3.5 h-3.5 text-[var(--text-muted)] hidden sm:block" />
              </button>

              {userMenuOpen && (
                <>
                  <div
                    className="fixed inset-0 z-40"
                    onClick={() => setUserMenuOpen(false)}
                  />
                  <div className="absolute right-0 mt-2 w-72 rounded-2xl bg-[var(--bg-surface)] border border-[var(--border-soft)] shadow-xl z-50 p-2">
                    <div className="px-3 py-2.5 border-b border-[var(--border-soft)]">
                      <div className="text-sm font-bold text-[var(--text-main)] truncate">
                        {user.displayName}
                      </div>
                      <div className="text-xs text-[var(--text-muted)] truncate">
                        {roleLabel} · {user.email}
                      </div>
                    </div>

                    <div className="py-1.5 space-y-0.5">
                      <Link
                        href="/profil"
                        className="flex items-center gap-2.5 px-3 py-2 rounded-lg text-sm font-medium text-[var(--text-main)] hover:bg-[var(--bg-subtle)]"
                      >
                        <UserCheck className="w-4 h-4 text-[var(--text-muted)]" />
                        <span>Mein Profil &amp; Darstellung</span>
                      </Link>
                      <Link
                        href="/hilfe"
                        className="flex items-center gap-2.5 px-3 py-2 rounded-lg text-sm font-medium text-[var(--text-main)] hover:bg-[var(--bg-subtle)]"
                      >
                        <HelpCircle className="w-4 h-4 text-[var(--text-muted)]" />
                        <span>Einführung &amp; Hilfe</span>
                      </Link>
                    </div>

                    {isDemoMode && (
                      <div className="border-t border-[var(--border-soft)] py-1.5">
                        <div className="px-3 py-1 text-[11px] font-semibold uppercase tracking-wider text-[var(--text-muted)]">
                          Demo-Konto wechseln
                        </div>
                        <div className="max-h-48 overflow-y-auto space-y-0.5 px-1">
                          {DEMO_ACCOUNTS.map((acc) => (
                            <button
                              key={acc.id}
                              type="button"
                              onClick={async () => {
                                await switchDemoAccountAction(acc.id);
                                setUserMenuOpen(false);
                                router.refresh();
                              }}
                              className={clsx(
                                "w-full text-left px-2.5 py-1.5 rounded-lg text-xs transition-colors cursor-pointer",
                                acc.id === user.userId
                                  ? "bg-[var(--brand-primary-soft)] text-[var(--brand-primary-text)] font-semibold"
                                  : "text-[var(--text-main)] hover:bg-[var(--bg-subtle)]"
                              )}
                            >
                              <div className="truncate">{acc.displayName}</div>
                              <div className="text-[11px] text-[var(--text-muted)] truncate">
                                {acc.roleSummary}
                              </div>
                            </button>
                          ))}
                        </div>
                      </div>
                    )}

                    <div className="border-t border-[var(--border-soft)] pt-1.5">
                      <form action={logoutAction}>
                        <button
                          type="submit"
                          className="w-full flex items-center gap-2.5 px-3 py-2 rounded-lg text-sm font-semibold text-[var(--danger)] hover:bg-[var(--danger-soft)] transition-colors cursor-pointer"
                        >
                          <LogOut className="w-4 h-4" />
                          <span>Abmelden</span>
                        </button>
                      </form>
                    </div>
                  </div>
                </>
              )}
            </div>
          </div>
        </div>
      </header>

      {/* Contextual Sub-Navigation Strip (only in multi-page workspaces) */}
      {subTabs.length > 0 && (
        <div className="bg-[var(--bg-surface)]/85 backdrop-blur-sm border-b border-[var(--border-soft)]">
          <div className="max-w-[1200px] mx-auto px-4 sm:px-6 py-2 flex items-center gap-1.5 flex-wrap">
            {subTabs.map((tab) => {
              const Icon = tab.icon;
              const active =
                pathname === tab.href || pathname.startsWith(tab.href + "/");
              return (
                <Link
                  key={tab.href}
                  href={tab.href}
                  className={clsx(
                    "inline-flex items-center gap-2 px-3 py-1.5 rounded-[10px] text-xs sm:text-sm font-semibold transition-colors",
                    active
                      ? "bg-[var(--brand-primary-soft)] text-[var(--brand-primary-text)] border border-[var(--brand-primary)]/20"
                      : "text-[var(--text-muted)] hover:text-[var(--text-main)] hover:bg-[var(--bg-subtle)]"
                  )}
                >
                  <Icon className="w-3.5 h-3.5" />
                  <span>{tab.label}</span>
                  {tab.badge !== undefined && (
                    <span className="inline-flex items-center justify-center min-w-[18px] h-[18px] px-1 rounded-full text-[11px] font-bold bg-[var(--brand-accent-soft)] text-[var(--brand-accent-text)]">
                      {tab.badge}
                    </span>
                  )}
                </Link>
              );
            })}
          </div>
        </div>
      )}

      {/* Main Content Container */}
      <main className="flex-1 w-full max-w-[1200px] mx-auto px-4 sm:px-6 pt-7 sm:pt-8 pb-24 md:pb-14">
        {children}
      </main>

      {/* Fixed Mobile Bottom Navigation (5 clean tabs, zero drawer scrollbar) */}
      <nav
        aria-label="Mobile Schnellnavigation"
        className="md:hidden fixed bottom-0 inset-x-0 z-40 h-16 bg-[var(--bg-surface)] border-t border-[var(--border-soft)] flex items-center justify-around px-1"
      >
        {workspaces.map((ws) => {
          const isActive = activeWorkspace === ws.key;
          const Icon =
            ws.key === "overview"
              ? LayoutGrid
              : ws.key === "liturgy"
              ? Church
              : ws.key === "calendar"
              ? Calendar
              : ws.key === "community"
              ? Users
              : Shield;
          return (
            <Link
              key={ws.key}
              href={ws.href}
              className={clsx(
                "relative flex flex-col items-center justify-center gap-0.5 px-2.5 py-1.5 rounded-xl text-[11px] font-semibold transition-colors",
                isActive
                  ? "bg-[var(--brand-primary-soft)] text-[var(--brand-primary-text)]"
                  : "text-[var(--text-muted)]"
              )}
            >
              <Icon className="w-4 h-4" />
              <span>{ws.mobileLabel}</span>
              {ws.badge !== undefined && (
                <span className="absolute -top-0.5 right-1 min-w-[16px] h-[16px] px-1 rounded-full text-[10px] font-bold bg-[var(--brand-accent)] text-white flex items-center justify-center">
                  {ws.badge}
                </span>
              )}
            </Link>
          );
        })}
      </nav>

      <CommandPalette
        open={paletteOpen}
        onClose={() => setPaletteOpen(false)}
        user={user}
        items={searchItems}
      />
    </div>
  );
}
