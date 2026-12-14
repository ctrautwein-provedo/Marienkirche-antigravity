import { cache } from "react";
import { DemoParishStore } from "@/lib/data/demo-store";
import { SupabaseParishStore } from "@/lib/data/supabase-store";
import { ParishStore } from "@/lib/data/types";
import { isSupabaseConfigured } from "@/lib/supabase/config";

export const getParishStore = cache((): ParishStore =>
  isSupabaseConfigured() ? new SupabaseParishStore() : new DemoParishStore()
);
