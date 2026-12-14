import { expect, test } from "@playwright/test";
import { attachErrorGuards, isLiveTarget } from "./helpers/perf";

test.describe("Authentication & Role Isolation", () => {
  test("redirects unauthenticated visitors from protected routes to /login", async ({
    page,
  }) => {
    for (const target of ["/", "/chat", "/kirchenvorstand"]) {
      await page.goto(target);
      await expect(page).toHaveURL(/\/login(\?next=.*)?$/);
    }
  });

  test("shows error message on invalid credentials and recovers button state", async ({
    page,
  }) => {
    const guards = attachErrorGuards(page);
    await page.goto("/login");

    await page.locator('input[type="email"]').fill("unbekannt@kirchgemeinde.local");
    await page.locator('input[type="password"]').fill("FalschesPasswort123!");

    const submit = page.locator('button[type="submit"]');
    await submit.click();

    await expect(
      page.getByText(/Anmeldung fehlgeschlagen|ungültig|Invalid/i)
    ).toBeVisible();
    await expect(submit).toBeEnabled();
    await expect(submit).toHaveAttribute("aria-busy", "false");
    guards.assertNoErrors();
  });

  test("valid login shows loading feedback and redirects to dashboard", async ({
    page,
  }) => {
    test.skip(isLiveTarget(), "Demo credentials are only used against local demo mode");
    const guards = attachErrorGuards(page);

    await page.goto("/login");
    await page.locator('input[type="email"]').fill("admin@kirchgemeinde.local");
    await page.locator('input[type="password"]').fill("Gemeinde2026!");

    const submit = page.locator('button[type="submit"]');
    await submit.click();

    await expect(page).toHaveURL(/\/$/);
    await expect(page.getByRole("heading", { name: /Guten Tag/i })).toBeVisible();
    guards.assertNoErrors();
  });

  test("registration page validates and submits in local demo mode", async ({
    page,
  }) => {
    test.skip(isLiveTarget(), "Avoid creating real pending accounts on live Supabase");
    const guards = attachErrorGuards(page);

    await page.goto("/registrieren");
    await expect(
      page.getByRole("heading", { name: /Zugang zum Gemeindeportal anfragen/i })
    ).toBeVisible();

    await page.getByPlaceholder("Vor- und Nachname").fill("E2E Testperson");
    await page.getByPlaceholder("name@beispiel.de").fill(`e2e-${Date.now()}@beispiel.de`);
    await page.locator('input[type="password"]').fill("SicheresPasswort1!");
    await page.locator('button[type="submit"]').click();

    await expect(page.getByText("Registrierung eingegangen")).toBeVisible();
    guards.assertNoErrors();
  });

  test("regular member cannot access Kirchenvorstand or Verwaltung", async ({
    page,
  }) => {
    test.skip(isLiveTarget(), "Role isolation test uses local demo member account");
    const guards = attachErrorGuards(page);

    await page.goto("/login");
    await page.locator('input[type="email"]').fill("mitglied@kirchgemeinde.local");
    await page.locator('input[type="password"]').fill("Gemeinde2026!");
    await page.locator('button[type="submit"]').click();

    await expect(page).toHaveURL(/\/$/);
    await expect(page.getByRole("link", { name: /^Leitung$/ })).toHaveCount(0);

    await page.goto("/kirchenvorstand");
    await expect(page.getByRole("heading", { name: "Kein Zugriff" })).toBeVisible();

    await page.goto("/verwaltung");
    await expect(page.getByRole("heading", { name: "Kein Zugriff" })).toBeVisible();
    guards.assertNoErrors();
  });
});
