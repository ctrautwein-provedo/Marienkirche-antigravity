import { spawn } from "node:child_process";

const extraArgs = process.argv.slice(2);
const defaultTargets =
  extraArgs.length > 0
    ? extraArgs
    : ["e2e/performance.spec.ts", "e2e/navigation-layout.spec.ts"];

const env = {
  ...process.env,
  PLAYWRIGHT_BASE_URL:
    process.env.PLAYWRIGHT_BASE_URL || "https://marienkirchgemeinde.vercel.app",
};

const child =
  process.platform === "win32"
    ? spawn(
        "cmd.exe",
        ["/d", "/s", "/c", "npx.cmd", "playwright", "test", ...defaultTargets],
        { stdio: "inherit", env }
      )
    : spawn("npx", ["playwright", "test", ...defaultTargets], {
        stdio: "inherit",
        env,
      });

child.on("exit", (code) => {
  process.exit(code ?? 1);
});
