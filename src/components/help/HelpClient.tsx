"use client";

import { ArrowRight, CheckCircle2, Compass, RotateCcw } from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { saveOnboardingAction } from "@/app/actions/portal";
import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Card } from "@/components/ui/Card";
import { IconTile } from "@/components/ui/IconTile";
import { PageHeader } from "@/components/ui/PageHeader";
import { OnboardingTopic } from "@/lib/onboarding-catalog";
import { UserOnboardingState } from "@/lib/types";

export function HelpClient({
  topics,
  state,
}: {
  topics: OnboardingTopic[];
  state: UserOnboardingState;
}) {
  const router = useRouter();
  const completed = new Set(state.completedTopicKeys);
  const completedCount = topics.filter((t) => completed.has(t.key)).length;
  const pct = topics.length > 0 ? Math.round((completedCount / topics.length) * 100) : 0;

  async function toggleTopic(key: string) {
    const nextCompleted = completed.has(key)
      ? state.completedTopicKeys.filter((k) => k !== key)
      : [...state.completedTopicKeys, key];
    const allDone = topics.every((t) => nextCompleted.includes(t.key));
    await saveOnboardingAction({
      status: allDone ? "Completed" : "InProgress",
      currentTopicKey: key,
      currentStepIndex: 0,
      completedTopicKeys: nextCompleted,
      hideResumeBanner: state.hideResumeBanner,
    });
    router.refresh();
  }

  async function resetTour() {
    await saveOnboardingAction({
      status: "NotStarted",
      currentTopicKey: null,
      currentStepIndex: 0,
      completedTopicKeys: [],
      hideResumeBanner: false,
    });
    router.refresh();
  }

  return (
    <div className="space-y-6">
      <PageHeader
        overline="Orientierung"
        title="Einführung & Hilfe"
        subtitle="Die Arbeitsbereiche des Marienkirche Portals Schritt für Schritt erklärt."
        actions={
          <Button variant="outline" size="sm" onClick={resetTour}>
            <RotateCcw className="w-3.5 h-3.5" />
            <span>Fortschritt zurücksetzen</span>
          </Button>
        }
      />

      <Card variant="hero">
        <div className="flex items-center justify-between gap-3 mb-3">
          <div className="flex items-center gap-2.5 text-sm font-bold">
            <IconTile size="sm" tone="primary">
              <Compass className="w-4 h-4" />
            </IconTile>
            <span>Ihr Orientierungs-Fortschritt</span>
          </div>
          <Badge variant={pct === 100 ? "success" : "primary"}>
            {completedCount} von {topics.length} Themen
          </Badge>
        </div>
        <div className="h-2.5 rounded-full bg-[var(--bg-surface)] border border-[var(--border-soft)] overflow-hidden">
          <div
            className="h-full bg-[var(--brand-primary)] transition-all"
            style={{ width: `${pct}%` }}
          />
        </div>
      </Card>

      <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
        {topics.map((topic) => {
          const isDone = completed.has(topic.key);
          return (
            <Card key={topic.key} interactive className="flex flex-col justify-between gap-4">
              <div className="space-y-2.5">
                <div className="flex items-start justify-between gap-2">
                  <h2 className="text-base font-bold text-[var(--text-main)]">
                    {topic.title}
                  </h2>
                  {isDone && (
                    <Badge variant="success">
                      <CheckCircle2 className="w-3 h-3" /> Erledigt
                    </Badge>
                  )}
                </div>
                <p className="text-xs text-[var(--text-muted)]">{topic.summary}</p>
                <ul className="space-y-1.5 text-xs text-[var(--text-main)] list-disc pl-4">
                  {topic.steps.map((s, idx) => (
                    <li key={idx} className="leading-relaxed">
                      {s}
                    </li>
                  ))}
                </ul>
              </div>

              <div className="flex items-center justify-between gap-2 pt-3 border-t border-[var(--border-soft)]">
                <Button
                  size="sm"
                  variant={isDone ? "outline" : "primary"}
                  onClick={() => toggleTopic(topic.key)}
                >
                  {isDone ? "Als offen markieren" : "Verstanden & abhaken"}
                </Button>
                <Link
                  href={topic.route}
                  className="inline-flex items-center gap-1 text-xs font-semibold text-[var(--brand-primary-text)] hover:underline"
                >
                  <span>Bereich öffnen</span>
                  <ArrowRight className="w-3.5 h-3.5" />
                </Link>
              </div>
            </Card>
          );
        })}
      </div>
    </div>
  );
}
