import { NextResponse } from "next/server";
import { createSupabaseServerClient } from "@/lib/supabase/server";
import { isSupabaseConfigured } from "@/lib/supabase/config";

export async function GET(request: Request) {
  const { searchParams, origin } = new URL(request.url);
  const code = searchParams.get("code");
  const next = searchParams.get("next") || "/";
  const safeNext = next.startsWith("/") && !next.startsWith("//") ? next : "/";

  if (isSupabaseConfigured() && code) {
    const supabase = await createSupabaseServerClient();
    const { error } = await supabase.auth.exchangeCodeForSession(code);
    if (!error) {
      const {
        data: { user },
      } = await supabase.auth.getUser();
      if (user) {
        const { data: profile } = await supabase
          .from("profiles")
          .select("is_active, approval_status")
          .eq("id", user.id)
          .maybeSingle();

        if (!profile?.is_active || profile.approval_status === "Rejected") {
          await supabase.auth.signOut();
          return NextResponse.redirect(`${origin}/login?error=auth`);
        }
        if (profile.approval_status === "Pending") {
          await supabase.auth.signOut();
          return NextResponse.redirect(`${origin}/login?status=confirmed_pending`);
        }
      }
      return NextResponse.redirect(`${origin}${safeNext}`);
    }
  }

  return NextResponse.redirect(`${origin}/login?error=auth`);
}
