import { defineConfig, devices } from '@playwright/test';

/**
 * UMBRACO_URL   backoffice/site URL, e.g. https://localhost:44319 (default: v17 site)
 * FRONTEND_URL  example frontend the site's HeadlessPreview:Url points at, e.g. http://localhost:3319
 * E2E_JUNIT_FILE junit report path (build.ps1 collects counts from it).
 * All are set by build.ps1 e2e; defaults match `./build.ps1 run -Umbraco 17` + the v17 frontend.
 */
export const umbracoUrl = process.env.UMBRACO_URL ?? 'https://localhost:44317';
export const frontendUrl = process.env.FRONTEND_URL ?? 'http://localhost:3317';
export const storageState = 'playwright/.auth/admin.json';

export default defineConfig({
  testDir: './tests',
  timeout: 90_000,
  expect: { timeout: 20_000 },
  fullyParallel: false,
  workers: 1,
  retries: process.env.CI ? 1 : 0,
  forbidOnly: !!process.env.CI,
  reporter: [['list'], ['junit', { outputFile: process.env.E2E_JUNIT_FILE ?? 'test-results/junit.xml' }]],
  use: {
    baseURL: umbracoUrl,
    ignoreHTTPSErrors: true,
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [
    { name: 'setup', testMatch: /.*\.setup\.ts/ },
    {
      name: 'chromium',
      use: { ...devices['Desktop Chrome'], storageState },
      dependencies: ['setup'],
    },
  ],
});
