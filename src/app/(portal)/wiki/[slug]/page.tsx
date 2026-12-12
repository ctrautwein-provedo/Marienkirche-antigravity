import { notFound, redirect } from "next/navigation";
import { WikiDetailClient } from "@/components/wiki/WikiDetailClient";
import { Card } from "@/components/ui/Card";
import { getParishStore } from "@/lib/data";

export const dynamic = "force-dynamic";

export default async function WikiDetailPage({
  params,
}: {
  params: Promise<{ slug: string }>;
}) {
  const { slug } = await params;
  const store = getParishStore();
  const user = await store.getCurrentUser();
  if (!user) redirect("/login");

  try {
    const page = await store.getWikiPageBySlug(slug, user);
    if (!page) notFound();
    return <WikiDetailClient user={user} page={page} />;
  } catch {
    return (
      <Card>
        <h1 className="text-lg font-bold">Kein Zugriff</h1>
        <p className="text-sm text-[var(--text-muted)] mt-1">
          Diese Wiki-Seite ist auf eine bestimmte Gruppe oder den Kirchenvorstand beschränkt.
        </p>
      </Card>
    );
  }
}
