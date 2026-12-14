import { expect, test } from "@playwright/test";
import { attachErrorGuards, hasLiveAuth, isLiveTarget } from "./helpers/perf";

test.describe("Module Smoke Tests", () => {
  test.skip(
    isLiveTarget() && !hasLiveAuth(),
    "Set E2E_EMAIL and E2E_PASSWORD to test authenticated live modules"
  );

  test("calendar view and .ics export work cleanly", async ({ page, request }) => {
    const guards = attachErrorGuards(page);

    await page.goto("/kalender");
    await expect(page.getByRole("heading", { name: /Gemeindekalender/i })).toBeVisible();

    const icsRes = await request.get("/api/kalender/export.ics");
    expect(icsRes.status()).toBe(200);
    const contentType = icsRes.headers()["content-type"] || "";
    expect(contentType).toContain("text/calendar");
    const body = await icsRes.text();
    expect(body).toContain("BEGIN:VCALENDAR");
    expect(body).toContain("END:VCALENDAR");

    guards.assertNoErrors();
  });

  test("groups list and detail page render", async ({ page }) => {
    const guards = attachErrorGuards(page);

    await page.goto("/gruppen");
    await expect(page.getByRole("heading", { name: /Gruppen & Kreise/i })).toBeVisible();
    await expect(page.getByText(/Kantoreichor/i).first()).toBeVisible();

    await page.goto("/gruppen/1");
    await expect(page.getByRole("heading", { name: /Kantoreichor/i })).toBeVisible();

    guards.assertNoErrors();
  });

  test("wiki, mithelfen, chat, and tickets render cleanly", async ({ page }) => {
    const guards = attachErrorGuards(page);

    await page.goto("/wiki");
    await expect(page.getByRole("heading", { name: /^Wiki$/i })).toBeVisible();

    await page.goto("/mithelfen");
    await expect(page.getByRole("heading", { name: /^Mithelfen$/i })).toBeVisible();

    await page.goto("/chat");
    await expect(page.getByRole("heading", { name: /Austausch & Chat/i })).toBeVisible();

    await page.goto("/tickets");
    await expect(page.getByRole("heading", { name: /Aufgaben & Tickets/i })).toBeVisible();

    guards.assertNoErrors();
  });
});
