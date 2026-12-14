import { expect, test } from "@playwright/test";
import {
  getPerfBudget,
  hasLiveAuth,
  isLiveTarget,
  measureRouteLoad,
  type RoutePerfMetric,
  writePerfSummary,
} from "./helpers/perf";

const PUBLIC_ROUTES = ["/login", "/registrieren"];
const PORTAL_ROUTES = [
  "/",
  "/gottesdienste",
  "/kalender",
  "/gruppen",
  "/chat",
  "/wiki",
  "/tickets",
  "/kirchenvorstand",
];

test.describe("Performance & Web Vitals Budgets", () => {
  test("/api/health responds within budget and runs in fra1 when live", async ({
    request,
  }) => {
    const budget = getPerfBudget();

    // Warm one request, then measure
    await request.get("/api/health");
    const started = performance.now();
    const res = await request.get("/api/health");
    const elapsedMs = Math.round(performance.now() - started);

    expect(res.status()).toBe(200);
    const json = (await res.json()) as { status?: string; mode?: string };
    expect(json.status).toBe("ok");

    if (isLiveTarget()) {
      expect(json.mode).toBe("supabase");
      const vercelId = res.headers()["x-vercel-id"] || "";
      expect(
        vercelId,
        `Expected Vercel function to execute in fra1, got x-vercel-id=${vercelId}`
      ).toContain("fra1");
    }

    console.log(
      `/api/health | status=${res.status()} | elapsed=${elapsedMs}ms | budget=${budget.healthMs}ms`
    );
    expect(elapsedMs).toBeLessThanOrEqual(budget.healthMs);
  });

  test("public auth routes meet Web Vitals budgets", async ({ browser }) => {
    const budget = getPerfBudget();
    const context = await browser.newContext({
      storageState: { cookies: [], origins: [] },
    });
    const page = await context.newPage();
    const metrics: RoutePerfMetric[] = [];

    try {
      // Warm TLS/CDN/asset cache once before collecting warmed timings
      await page.goto("/login", { waitUntil: "networkidle" });

      for (const route of PUBLIC_ROUTES) {
        const m = await measureRouteLoad(page, route);
        metrics.push(m);
        expect(m.status, `HTTP status for ${route}`).toBe(200);
        expect(m.failedRequests, `Failed subrequests on ${route}`).toBe(0);
        expect(m.ttfbMs, `TTFB on ${route}`).toBeLessThanOrEqual(budget.routeTtfbMs);
        expect(m.lcpMs, `LCP on ${route}`).toBeLessThanOrEqual(budget.routeLcpMs);
        expect(m.cls, `CLS on ${route}`).toBeLessThanOrEqual(budget.cls);
      }
    } finally {
      await context.close();
      writePerfSummary(metrics);
    }
  });

  test("authenticated portal routes meet TTFB, LCP, CLS, and request budgets", async ({
    page,
  }) => {
    test.skip(
      isLiveTarget() && !hasLiveAuth(),
      "Set E2E_EMAIL and E2E_PASSWORD to measure authenticated live routes"
    );

    const budget = getPerfBudget();
    const metrics: RoutePerfMetric[] = [];

    // Warm overview once before collecting warmed timings
    await page.goto("/", { waitUntil: "networkidle" });

    for (const route of PORTAL_ROUTES) {
      const m = await measureRouteLoad(page, route);
      metrics.push(m);

      const ttfbLimit = route === "/" ? budget.overviewTtfbMs : budget.routeTtfbMs;
      const lcpLimit = route === "/" ? budget.overviewLcpMs : budget.routeLcpMs;

      expect(m.status, `HTTP status for ${route}`).toBe(200);
      expect(m.failedRequests, `Failed requests on ${route}`).toBe(0);
      expect(m.ttfbMs, `TTFB on ${route}`).toBeLessThanOrEqual(ttfbLimit);
      expect(m.lcpMs, `LCP on ${route}`).toBeLessThanOrEqual(lcpLimit);
      expect(m.cls, `CLS on ${route}`).toBeLessThanOrEqual(budget.cls);
    }

    writePerfSummary(metrics);
  });

  test("client-side tab switches stay snappy", async ({ page }) => {
    test.skip(
      isLiveTarget() && !hasLiveAuth(),
      "Set E2E_EMAIL and E2E_PASSWORD to measure live client tab switches"
    );

    const budget = getPerfBudget();
    await page.goto("/", { waitUntil: "networkidle" });

    const transitions: Array<{
      linkName: RegExp;
      url: RegExp;
      heading: RegExp;
    }> = [
      { linkName: /^Termine$/i, url: /\/kalender/, heading: /Gemeindekalender/i },
      {
        linkName: /^Gemeindeleben/i,
        url: /\/gruppen/,
        heading: /Gruppen & Kreise/i,
      },
      { linkName: /^Übersicht$/i, url: /\/$/, heading: /Guten Tag/i },
    ];

    for (const step of transitions) {
      const started = performance.now();
      await page.locator("header nav").getByRole("link", { name: step.linkName }).click();
      await expect(page).toHaveURL(step.url);
      await expect(page.getByRole("heading", { name: step.heading })).toBeVisible();
      const elapsedMs = Math.round(performance.now() - started);
      console.log(
        `Tab switch -> ${step.url} | elapsed=${elapsedMs}ms | budget=${budget.tabSwitchMs}ms`
      );
      expect(elapsedMs).toBeLessThanOrEqual(budget.tabSwitchMs);
    }
  });

  test("login button shows immediate spinner feedback on click", async ({ browser }) => {
    test.skip(isLiveTarget(), "Spinner timing test runs against local server");
    const budget = getPerfBudget();
    const context = await browser.newContext({
      storageState: { cookies: [], origins: [] },
    });
    const page = await context.newPage();

    try {
      await page.goto("/login", { waitUntil: "networkidle" });
      await page.locator('input[type="email"]').fill("admin@kirchgemeinde.local");
      await page.locator('input[type="password"]').fill("Gemeinde2026!");

      const submit = page.locator('button[type="submit"]');
      const started = performance.now();
      await submit.click();

      await expect(
        page
          .locator('button[type="submit"][aria-busy="true"]')
          .or(page.getByRole("heading", { name: /Guten Tag/i }))
      ).toBeVisible();
      const feedbackMs = Math.round(performance.now() - started);
      console.log(`Click-to-feedback on /login: ${feedbackMs}ms`);
      expect(feedbackMs).toBeLessThanOrEqual(budget.feedbackMs);
    } finally {
      await context.close();
    }
  });
});
