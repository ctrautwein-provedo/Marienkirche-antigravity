import { redirect } from "next/navigation";
import { HelpClient } from "@/components/help/HelpClient";
import { getParishStore } from "@/lib/data";
import { getOnboardingTopicsForUser } from "@/lib/onboarding-catalog";

export const dynamic = "force-dynamic";

export default async function HelpPage() {
  const store = getParishStore();
  const user = await store.getCurrentUser();
  if (!user) redirect("/login");

  const [topics, state] = await Promise.all([
    Promise.resolve(getOnboardingTopicsForUser(user)),
    store.getOnboardingState(user.userId),
  ]);

  return <HelpClient topics={topics} state={state} />;
}
