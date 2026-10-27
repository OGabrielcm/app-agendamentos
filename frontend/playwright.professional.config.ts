import { defineConfig } from "@playwright/test";

export default defineConfig({
  testDir: "./e2e-professional",
  workers: 1,
  retries: 0,
  timeout: 30000,
  expect: { timeout: 5000 },
  reporter: "list",
  outputDir: "../work/qa/professional-mocked",
  use: {
    baseURL: "http://127.0.0.1:43217",
    browserName: "chromium",
    viewport: { width: 1440, height: 1000 },
    locale: "pt-BR",
    trace: "off",
    screenshot: "only-on-failure",
  },
  webServer: {
    command: "npm run dev:mock",
    url: "http://127.0.0.1:43217",
    reuseExistingServer: false,
    env: { VITE_API_BASE_URL: "", VITE_PROFESSIONAL_MODE: "true" },
  },
});
