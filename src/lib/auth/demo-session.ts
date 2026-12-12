import { createHmac, timingSafeEqual } from "crypto";

export const DEMO_SESSION_COOKIE = "gemeinde_demo_session";
const SECRET =
  process.env.DEMO_SESSION_SECRET || "gemeindeapp-local-demo-secret-2026";

export function signDemoUserId(userId: string): string {
  const sig = createHmac("sha256", SECRET).update(userId).digest("hex");
  return `${userId}.${sig}`;
}

export function verifyDemoSessionToken(token: string | undefined): string | null {
  if (!token) return null;
  const idx = token.lastIndexOf(".");
  if (idx <= 0) return null;
  const userId = token.slice(0, idx);
  const sig = token.slice(idx + 1);
  const expected = createHmac("sha256", SECRET).update(userId).digest("hex");
  const a = Buffer.from(sig, "utf8");
  const b = Buffer.from(expected, "utf8");
  if (a.length !== b.length) return null;
  return timingSafeEqual(a, b) ? userId : null;
}
