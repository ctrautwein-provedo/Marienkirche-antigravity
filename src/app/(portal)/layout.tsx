import { redirect } from "next/navigation";
import type { ReactNode } from "react";
import { AppShell } from "@/components/layout/AppShell";
import { SearchableItem } from "@/components/layout/CommandPalette";
import { getParishStore } from "@/lib/data";
import { isSupabaseConfigured } from "@/lib/supabase/config";

export const dynamic = "force-dynamic";

export default async function PortalLayout({
  children,
}: {
  children: ReactNode;
}) {
  const store = getParishStore();
  const user = await store.getCurrentUser();
  if (!user) {
    redirect("/login");
  }

  const [unreadChatCount, pendingRegistrationsCount, groups, wikiPages, members] =
    await Promise.all([
      store.getTotalUnreadChatCount(user),
      user.canApproveRegistrations ? store.getPendingRegistrationsCount() : 0,
      store.getAllGroups(),
      store.getAccessibleWikiPages(user),
      store.getApprovedProfiles(),
    ]);

  const searchItems: SearchableItem[] = [
    ...groups.map((g) => ({
      id: `grp-${g.id}`,
      label: g.name,
      subtitle: g.category,
      href: `/gruppen/${g.id}`,
      group: "Gruppen" as const,
    })),
    ...wikiPages.map((w) => ({
      id: `wiki-${w.id}`,
      label: w.title,
      subtitle: w.enableBuffetList ? "Mithelfen" : "Wiki",
      href: `/wiki/${w.slug}`,
      group: "Wiki & Listen" as const,
    })),
    ...members.map((m) => ({
      id: `mem-${m.id}`,
      label: m.displayName,
      subtitle: "Mitglied",
      href: `/mitglieder?q=${encodeURIComponent(m.displayName)}`,
      group: "Mitglieder" as const,
    })),
  ];

  return (
    <AppShell
      user={user}
      unreadChatCount={unreadChatCount}
      pendingRegistrationsCount={pendingRegistrationsCount}
      isDemoMode={!isSupabaseConfigured()}
      searchItems={searchItems}
    >
      {children}
    </AppShell>
  );
}
