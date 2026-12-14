import { expect, test } from "@playwright/test";
import { attachErrorGuards, isLiveTarget } from "./helpers/perf";

test.describe("Dashboard Core Workflows (Übersicht)", () => {
  test.skip(isLiveTarget(), "Mutating dashboard tests run only in local demo mode");

  test("renders all key overview sections and completes 1-click actions", async ({
    page,
  }) => {
    const guards = attachErrorGuards(page);
    await page.goto("/");

    await expect(page.getByRole("heading", { name: /Guten Tag/i })).toBeVisible();
    await expect(page.getByRole("heading", { name: /Offene Dienste/i })).toBeVisible();
    await expect(
      page.getByRole("heading", { name: /Meine Aufgaben & Tickets/i })
    ).toBeVisible();
    await expect(page.getByRole("heading", { name: /Nächste Termine/i })).toBeVisible();
    await expect(page.getByRole("heading", { name: /Meine Gruppen/i })).toBeVisible();
    await expect(
      page.getByRole("heading", { name: /Aktive Mitbringlisten/i })
    ).toBeVisible();

    // 1. Self-signup on first open worship slot
    const openSlotsCard = page
      .locator("div.rounded-\\[14px\\]")
      .filter({ has: page.getByRole("heading", { name: /Offene Dienste/i }) })
      .first();
    const signupBtn = openSlotsCard.getByRole("button", { name: "Übernehmen" }).first();
    if ((await signupBtn.count()) > 0) {
      await signupBtn.click();
      await expect(
        page.getByText("Vielen Dank! Sie wurden für den Dienst eingetragen.")
      ).toBeVisible();
    }

    // 2. Claim a KV task if open
    const kvCard = page
      .locator("div.rounded-\\[14px\\]")
      .filter({ hasText: "Exklusiv für den Kirchenvorstand" })
      .first();
    const kvClaimBtn = kvCard.getByRole("button", { name: "Übernehmen" }).first();
    if ((await kvClaimBtn.count()) > 0) {
      await expect(kvClaimBtn).toBeEnabled();
      await kvClaimBtn.click();
      await expect(
        page.getByText(/als Protokollant eingetragen|für die Andacht eingetragen/i)
      ).toBeVisible();
    }

    // 3. Toggle first ticket done checkbox
    const ticketToggle = page
      .locator('button[aria-label*="als erledigt markieren"], button[aria-label*="wieder öffnen"]')
      .first();
    if ((await ticketToggle.count()) > 0) {
      await expect(ticketToggle).toBeEnabled();
      await ticketToggle.click();
      await expect(
        page.getByText(/Aufgabe als erledigt markiert\.|Aufgabe wieder geöffnet\./i)
      ).toBeVisible();
    }

    guards.assertNoErrors();
  });
});
