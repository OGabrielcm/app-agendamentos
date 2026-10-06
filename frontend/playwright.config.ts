import { defineConfig } from "@playwright/test";
import fs from "node:fs";
import path from "node:path";
const env = JSON.parse(
  fs.readFileSync(
    process.env.QA_ENV_FILE || path.resolve("../work/ui-qa/environment.json"),
    "utf8",
  ),
);
export default defineConfig({
  testDir: "./e2e",
  workers: 1,
  retries: 0,
  timeout: 90000,
  expect: { timeout: 15000 },
  reporter: [
    ["list"],
    [
      "json",
      {
        outputFile:
          process.env.QA_RESULTS_FILE ||
          "../work/qa/ui-mvp-20260908/playwright-results.json",
      },
    ],
  ],
  use: {
    baseURL: env.uiUrl,
    browserName: (process.env.QA_BROWSER || "chromium") as
      | "chromium"
      | "firefox"
      | "webkit",
    launchOptions: process.env.QA_CHROMIUM_EXECUTABLE_PATH
      ? { executablePath: process.env.QA_CHROMIUM_EXECUTABLE_PATH }
      : undefined,
    viewport: { width: 1440, height: 1000 },
    locale: "pt-BR",
    trace: "off",
    screenshot: "only-on-failure",
  },
});
