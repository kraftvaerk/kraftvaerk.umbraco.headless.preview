import { test as setup } from '@playwright/test';
import { storageState } from '../playwright.config';
import { login } from './helpers';

setup('log in to the backoffice as admin@example.com', async ({ page }) => {
  await login(page);
  await page.context().storageState({ path: storageState });
});
