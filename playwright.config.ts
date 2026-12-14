import fs from "node:fs";
import path from "node:path";
import { defineConfig, devices } from "@playwright/test";

const baseURL = process.env.PLAYWRIGHT_BASE_URL || "http://127.0.0.1:3000";
const isLive = Boolean(
  process.env.PLAYWRIGHT_BASE_URL &&
    !baseURL.includes("127.0.0.1") &&
    !baseURL.includes("localhost")
);

const hasNextBuild = fs.existsSync(path.join(process.cwd(), ".next", "BUILD_ID"));
const localServerCommand = hasNextBuild
  ? "node node_modules/next/dist/bin/next start -p 3000 -H 127.0.0.1"
  : "npm run build && node node_modules/next/dist/bin/next start -p 3000 -H 127.0.0.1";

export default defineConfig({
  testDir: "./e2e",
  fullyParallel: false,
  workers: 1,
  timeout: 30_000,
  expect: {
    timeout: 10_000,
  },
  retries: process.env.CI ? 1 : 0,
  reporter: [["list"], ["html", { open: "never" }]],
  use: {
    baseURL,
    trace: "on-first-retry",
    screenshot: "only-on-failure",
  },
  webServer: isLive
    ? undefined
    : {
        command: localServerCommand,
        url: "http://127.0.0.1:3000/api/health",
        reuseExistingServer: !process.env.CI,
        timeout: 120_000,
      },
  projects: [
    {
      name: "setup",
      testMatch: /auth\.setup\.ts/,
    },
    {
      name: "unauthenticated",
      testMatch: /auth\.spec\.ts/,
      use: {
        ...devices["Desktop Chrome"],
        viewport: { width: 1440, height: 900 },
      },
    },
    {
      name: "desktop-chromium",
      dependencies: ["setup"],
      testIgnore: [/auth\.setup\.ts/, /auth\.spec\.ts/],
      use: {
        ...devices["Desktop Chrome"],
        viewport: { width: 1440, height: 900 },
        storageState: "e2e/.auth/admin.json",
      },
    },
    {
      name: "mobile-chromium",
      dependencies: ["setup"],
      testMatch: /navigation-layout\.spec\.ts/,
      use: {
        ...devices["Desktop Chrome"],
        viewport: { width: 390, height: 844 },
        hasTouch: true,
        isMobile: true,
        storageState: "e2e/.auth/admin.json",
      },
    },
  ],
});
