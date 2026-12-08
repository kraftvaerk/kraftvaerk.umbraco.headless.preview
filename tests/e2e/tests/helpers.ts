import { expect, type Page } from '@playwright/test';

export const adminEmail = 'admin@example.com';
export const adminPassword = '1234567890';

/** Seeded by sites/uSync (Content/home.config). */
export const homeKey = '3c9e8f20-6a1b-4d2c-8e3f-5a6b7c8d9e01';
export const deliveryApiKey = 'local-preview-api-key';

/** Logs in through the real backoffice login form. */
export async function login(page: Page) {
  await page.goto('/umbraco');
  await page.locator('input[name="username"]').fill(adminEmail);
  await page.locator('input[name="password"]').fill(adminPassword);
  await page.getByRole('button', { name: 'Login', exact: true }).click();
  await expect(page.getByRole('tab', { name: 'Content' }).or(page.getByRole('link', { name: 'Content' })).first())
    .toBeVisible({ timeout: 60_000 });
}
