import fs from "node:fs";
import path from "node:path";
import { expect, type Page } from "@playwright/test";

export interface PerfBudgets {
  healthMs: number;
  overviewTtfbMs: number;
  overviewLcpMs: number;
  routeTtfbMs: number;
  routeLcpMs: number;
  tabSwitchMs: number;
  cls: number;
  feedbackMs: number;
}

export const PERF_BUDGETS: { local: PerfBudgets; live: PerfBudgets } = {
  local: {
    healthMs: 250,
    overviewTtfbMs: 300,
    overviewLcpMs: 1200,
    routeTtfbMs: 300,
    routeLcpMs: 1200,
    tabSwitchMs: 600,
    cls: 0.05,
    feedbackMs: 150,
  },
  live: {
    healthMs: 500,
    overviewTtfbMs: 900,
    overviewLcpMs: 2000,
    routeTtfbMs: 800,
    routeLcpMs: 2000,
    tabSwitchMs: 900,
    cls: 0.1,
    feedbackMs: 150,
  },
};

export interface RoutePerfMetric {
  route: string;
  status: number;
  ttfbMs: number;
  fcpMs: number;
  lcpMs: number;
  cls: number;
  domContentLoadedMs: number;
  loadMs: number;
  requestCount: number;
  failedRequests: number;
  transferBytes: number;
  vercelId: string | null;
}

declare global {
  interface Window {
    __perfMetrics?: {
      lcp: number;
      fcp: number;
      cls: number;
    };
  }
}

export function isLiveTarget(): boolean {
  const url = process.env.PLAYWRIGHT_BASE_URL || "";
  return Boolean(url && !url.includes("127.0.0.1") && !url.includes("localhost"));
}

export function hasLiveAuth(): boolean {
  return Boolean(process.env.E2E_EMAIL && process.env.E2E_PASSWORD);
}

export function getPerfBudget(): PerfBudgets {
  return isLiveTarget() ? PERF_BUDGETS.live : PERF_BUDGETS.local;
}

export function attachErrorGuards(page: Page) {
  const consoleErrors: string[] = [];
  const pageErrors: string[] = [];
  const serverErrors: string[] = [];

  page.on("console", (msg) => {
    if (msg.type() === "error") {
      consoleErrors.push(msg.text());
    }
  });

  page.on("pageerror", (err) => {
    pageErrors.push(err.message);
  });

  page.on("response", (res) => {
    if (res.status() >= 500) {
      serverErrors.push(`${res.status()} ${res.url()}`);
    }
  });

  return {
    assertNoErrors() {
      expect(consoleErrors, `Console errors: ${consoleErrors.join(" | ")}`).toEqual([]);
      expect(pageErrors, `Page errors: ${pageErrors.join(" | ")}`).toEqual([]);
      expect(serverErrors, `Server 5xx errors: ${serverErrors.join(" | ")}`).toEqual([]);
    },
  };
}

export async function installWebVitalsObserver(page: Page) {
  await page.addInitScript(() => {
    window.__perfMetrics = { lcp: 0, fcp: 0, cls: 0 };

    try {
      new PerformanceObserver((list) => {
        const entries = list.getEntries();
        const last = entries[entries.length - 1];
        if (last && window.__perfMetrics) {
          window.__perfMetrics.lcp = last.startTime;
        }
      }).observe({ type: "largest-contentful-paint", buffered: true });
    } catch {
      // Unsupported observer type
    }

    try {
      new PerformanceObserver((list) => {
        for (const entry of list.getEntries()) {
          if (entry.name === "first-contentful-paint" && window.__perfMetrics) {
            window.__perfMetrics.fcp = entry.startTime;
          }
        }
      }).observe({ type: "paint", buffered: true });
    } catch {
      // Unsupported observer type
    }

    try {
      new PerformanceObserver((list) => {
        for (const entry of list.getEntries() as Array<
          PerformanceEntry & { value?: number; hadRecentInput?: boolean }
        >) {
          if (!entry.hadRecentInput && window.__perfMetrics) {
            window.__perfMetrics.cls += entry.value ?? 0;
          }
        }
      }).observe({ type: "layout-shift", buffered: true });
    } catch {
      // Unsupported observer type
    }
  });
}

export async function measureRouteLoad(
  page: Page,
  route: string
): Promise<RoutePerfMetric> {
  await installWebVitalsObserver(page);

  let requestCount = 0;
  let failedRequests = 0;
  let transferBytes = 0;
  let vercelId: string | null = null;

  const onResponse = (res: import("@playwright/test").Response) => {
    requestCount += 1;
    if (res.status() >= 400) {
      failedRequests += 1;
    }
    const headers = res.headers();
    const len = Number(headers["content-length"] || 0);
    if (Number.isFinite(len)) {
      transferBytes += len;
    }
    if (new URL(res.url()).pathname === route && headers["x-vercel-id"]) {
      vercelId = headers["x-vercel-id"];
    }
  };

  page.on("response", onResponse);
  let docStatus = 0;
  try {
    const response = await page.goto(route, { waitUntil: "networkidle" });
    docStatus = response?.status() ?? 0;
    await page.waitForTimeout(150);
  } finally {
    page.off("response", onResponse);
  }

  const raw = await page.evaluate(() => {
    const nav = performance.getEntriesByType("navigation")[0] as
      | PerformanceNavigationTiming
      | undefined;
    const vitals = window.__perfMetrics ?? { lcp: 0, fcp: 0, cls: 0 };
    return {
      ttfbMs: nav ? Math.round(nav.responseStart - nav.requestStart) : 0,
      domContentLoadedMs: nav ? Math.round(nav.domContentLoadedEventEnd) : 0,
      loadMs: nav ? Math.round(nav.loadEventEnd) : 0,
      fcpMs: Math.round(vitals.fcp),
      lcpMs: Math.round(vitals.lcp),
      cls: Number(vitals.cls.toFixed(4)),
    };
  });

  return {
    route,
    status: docStatus,
    ttfbMs: raw.ttfbMs,
    fcpMs: raw.fcpMs,
    lcpMs: raw.lcpMs > 0 ? raw.lcpMs : raw.fcpMs,
    cls: raw.cls,
    domContentLoadedMs: raw.domContentLoadedMs,
    loadMs: raw.loadMs,
    requestCount,
    failedRequests,
    transferBytes,
    vercelId,
  };
}

export function writePerfSummary(rows: RoutePerfMetric[]) {
  const dir = path.join(process.cwd(), "test-results");
  fs.mkdirSync(dir, { recursive: true });
  const outPath = path.join(dir, "perf-summary.json");
  fs.writeFileSync(
    outPath,
    JSON.stringify(
      {
        target: isLiveTarget() ? "live" : "local",
        baseURL: process.env.PLAYWRIGHT_BASE_URL || "http://127.0.0.1:3000",
        measuredAt: new Date().toISOString(),
        routes: rows,
      },
      null,
      2
    )
  );

  console.log("\n=== Performance Summary ===");
  for (const r of rows) {
    console.log(
      `${r.route.padEnd(18)} | status=${r.status} | TTFB=${String(r.ttfbMs).padStart(4)}ms | FCP=${String(r.fcpMs).padStart(4)}ms | LCP=${String(r.lcpMs).padStart(4)}ms | CLS=${r.cls.toFixed(3)} | reqs=${r.requestCount}${r.vercelId ? ` | ${r.vercelId}` : ""}`
    );
  }
  console.log("===========================\n");
}
