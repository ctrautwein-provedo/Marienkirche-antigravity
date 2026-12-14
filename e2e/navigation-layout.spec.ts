import { expect, test } from "@playwright/test";
import { attachErrorGuards, hasLiveAuth, isLiveTarget } from "./helpers/perf";

const PORTAL_ROUTES: Array<{ path: string; heading: RegExp }> = [
  { path: "/", heading: /Guten Tag/i },
  { path: "/gottesdienste", heading: /Gottesdienste/i },
  { path: "/kalender", heading: /Gemeindekalender/i },
  { path: "/gruppen", heading: /Gruppen & Kreise/i },
  { path: "/mitglieder", heading: /Mitgliederverzeichnis/i },
  { path: "/chat", heading: /Austausch & Chat/i },
  { path: "/wiki", heading: /^Wiki$/i },
  { path: "/mithelfen", heading: /^Mithelfen$/i },
  { path: "/tickets", heading: /Aufgaben & Tickets/i },
  { path: "/kirchenvorstand", heading: /Kirchenvorstand/i },
  { path: "/verwaltung", heading: /Verwaltung/i },
];

test.describe("Navigation, Layout & Error-Free Rendering", () => {
  test("all portal routes render cleanly without horizontal overflow or errors", async ({
    page,
  }) => {
    test.skip(
      isLiveTarget() && !hasLiveAuth(),
      "Set E2E_EMAIL and E2E_PASSWORD to test authenticated live routes"
    );
    const guards = attachErrorGuards(page);

    for (const item of PORTAL_ROUTES) {
      const response = await page.goto(item.path, { waitUntil: "domcontentloaded" });
      expect(response?.status(), `Unexpected HTTP status on ${item.path}`).toBe(200);
      await expect(
        page.getByRole("heading", { level: 1, name: item.heading })
      ).toBeVisible();

      const overflow = await page.evaluate(() => ({
        scrollWidth: document.documentElement.scrollWidth,
        innerWidth: window.innerWidth,
      }));
      expect(
        overflow.scrollWidth,
        `Horizontal overflow on ${item.path}: ${overflow.scrollWidth} > ${overflow.innerWidth}`
      ).toBeLessThanOrEqual(overflow.innerWidth + 1);
    }

    guards.assertNoErrors();
  });

  test("command palette (Ctrl+K) opens, filters, and closes", async ({
    page,
    isMobile,
  }) => {
    test.skip(Boolean(isMobile), "Keyboard shortcut check is desktop-only");
    test.skip(
      isLiveTarget() && !hasLiveAuth(),
      "Set E2E_EMAIL and E2E_PASSWORD to test authenticated live routes"
    );
    const guards = attachErrorGuards(page);

    await page.goto("/", { waitUntil: "networkidle" });
    await page.getByRole("button", { name: "Schnellsuche öffnen" }).waitFor({ state: "visible" });
    await page.locator("body").click({ position: { x: 10, y: 10 } });
    await page.keyboard.press("Control+k");

    const dialog = page.getByRole("dialog", { name: "Schnellsuche" });
    await expect(dialog).toBeVisible();

    await dialog.locator("input").fill("Termine");
    await expect(dialog.getByText("Termine", { exact: true }).first()).toBeVisible();

    await page.keyboard.press("Escape");
    await expect(dialog).toBeHidden();
    guards.assertNoErrors();
  });

  test("theme toggle switches light and dark mode without errors", async ({
    page,
    isMobile,
  }) => {
    test.skip(Boolean(isMobile), "Header toggle is tested on desktop");
    test.skip(
      isLiveTarget() && !hasLiveAuth(),
      "Set E2E_EMAIL and E2E_PASSWORD to test authenticated live routes"
    );
    const guards = attachErrorGuards(page);

    await page.goto("/");
    const toggle = page.locator(
      'header button[aria-label="Zu Dark Mode wechseln"], header button[aria-label="Zu Light Mode wechseln"]'
    );
    await expect(toggle).toBeVisible();

    const wasDark = await page.evaluate(() =>
      document.documentElement.classList.contains("dark")
    );
    await toggle.click();
    await expect
      .poll(() =>
        page.evaluate(() => document.documentElement.classList.contains("dark"))
      )
      .toBe(!wasDark);

    guards.assertNoErrors();
  });
});
