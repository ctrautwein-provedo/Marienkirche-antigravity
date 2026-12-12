export function isSupabaseConfigured(): boolean {
  const url = process.env.NEXT_PUBLIC_SUPABASE_URL?.trim();
  const anonKey = process.env.NEXT_PUBLIC_SUPABASE_ANON_KEY?.trim();
  return Boolean(
    url &&
      anonKey &&
      !url.includes("your-project-ref") &&
      !anonKey.includes("your-anon-key")
  );
}

export function getParishBranding() {
  return {
    name:
      process.env.NEXT_PUBLIC_PARISH_NAME?.trim() ||
      "Ev.-Luth. Marienkirchgemeinde Leipzig-Stötteritz",
    subtitle:
      process.env.NEXT_PUBLIC_PARISH_SUBTITLE?.trim() ||
      "Marienkirche · Lochmannstraße 1 / Dorstigstraße 5",
  };
}
