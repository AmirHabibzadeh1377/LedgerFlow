import { defineConfig } from "@playwright/test";
export default defineConfig({
  testDir: "./e2e",
  outputDir: "../../.local/results",
  use: {
    baseURL: process.env.BASE_URL || "http://localhost:5281",
    ignoreHTTPSErrors: true,
    channel: process.env.EDGE ? "msedge" : undefined,
  },
});
