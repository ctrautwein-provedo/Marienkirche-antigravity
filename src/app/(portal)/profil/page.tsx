import { redirect } from "next/navigation";
import { ProfileClient } from "@/components/profile/ProfileClient";
import { getParishStore } from "@/lib/data";

export const dynamic = "force-dynamic";

export default async function ProfilePage() {
  const store = getParishStore();
  const user = await store.getCurrentUser();
  if (!user) redirect("/login");

  const profile = await store.getProfileById(user.userId);
  if (!profile) redirect("/login");

  return <ProfileClient profile={profile} />;
}
