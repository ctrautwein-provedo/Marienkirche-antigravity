import fs from "node:fs";
import path from "node:path";
import { expect, test as setup } from "@playwright/test";
import { hasLiveAuth, isLiveTarget } from "./helpers/perf";

const AUTH_FILE = path.join(process.cwd(), "e2e", ".auth", "admin.json");

setup("authenticate test session", async ({ page }) => {
  fs.mkdirSync(path.dirname(AUTH_FILE), { recursive: true });

  if (isLiveTarget() && !hasLiveAuth()) {
    fs.writeFileSync(
      AUTH_FILE,
      JSON.stringify({ cookies: [], origins: [] }, null, 2)
    );
    return;
  }

  const email = isLiveTarget()
    ? process.env.E2E_EMAIL!
    : "admin@kirchgemeinde.local";
  const password = isLiveTarget()
    ? process.env.E2E_PASSWORD!
    : "Gemeinde2026!";

  await page.goto("/login");
  await page.locator('input[type="email"]').fill(email);
  await page.locator('input[type="password"]').fill(password);
  await page.locator('button[type="submit"]').click();

  await expect(page).toHaveURL(/\/$/, { timeout: 20_000 });
  await expect(page.getByRole("heading", { name: /Guten Tag/i })).toBeVisible();

  await page.context().storageState({ path: AUTH_FILE });
});
