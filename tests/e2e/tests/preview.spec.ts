import { expect, test } from '@playwright/test';
import { frontendUrl, umbracoUrl } from '../playwright.config';
import { deliveryApiKey, homeKey } from './helpers';

test.describe('Headless preview', () => {
  test('Save and preview opens the iframe preview and the frontend renders the draft', async ({ page, context }) => {
    const draftTitle = `E2E draft ${Date.now()}`;

    // Open the seeded Home node from the content tree.
    await page.goto('/umbraco/section/content');
    await page.locator('umb-tree-item, uui-menu-item').filter({ hasText: 'Home' }).first().click();
    await expect(page).toHaveURL(new RegExp(`/workspace/document/edit/${homeKey}`));

    // Change a property without publishing, then Save and preview.
    const title = page.getByRole('textbox', { name: 'Field for Title' });
    await expect(title).toHaveValue(/.+/);
    await title.fill(draftTitle);

    const popupPromise = context.waitForEvent('page');
    await page.getByRole('button', { name: 'Save and preview' }).click();
    const preview = await popupPromise;

    // The package replaced Umbraco's preview page.
    await expect(preview).toHaveURL(new RegExp(`/umbraco/preview\?.*id=${homeKey}`));
    const iframe = preview.locator('iframe#preview-frame');
    await expect(iframe).toBeAttached();
    await expect(preview.getByRole('toolbar', { name: 'Preview device selector' })).toBeVisible();

    // ... with an iframe pointing at the configured example frontend, carrying the handshake parameters.
    const src = new URL((await iframe.getAttribute('src'))!);
    expect(src.origin).toBe(new URL(frontendUrl).origin);
    expect(src.pathname).toBe('/preview');
    expect(src.searchParams.get('id')).toBe(homeKey);
    expect(src.searchParams.get('secret')).toMatch(/^[0-9a-f-]{36}$/);
    expect(src.searchParams.get('uid')).toBeTruthy();
    expect(src.searchParams.get('rand')).toMatch(/^[0-9a-f-]{36}$/);

    // The frontend exchanged the secret for a preview key and fetched the *draft* from the Delivery API.
    const frame = preview.frameLocator('iframe#preview-frame');
    await expect(frame.locator('#status')).toHaveAttribute('data-state', 'loaded');
    await expect(frame.locator('#content-id')).toHaveText(homeKey);
    await expect(frame.locator('#preview-key-state')).toHaveText('received');
    await expect(frame.locator('#title')).toHaveText(draftTitle);

    // The published version is unchanged (we only saved).
    const published = await page.request.get(`/umbraco/delivery/api/v2/content/item/${homeKey}`, {
      headers: { 'Api-Key': deliveryApiKey },
    });
    expect(published.ok()).toBeTruthy();
    expect((await published.json()).properties.title).not.toBe(draftTitle);
  });

  test('preview page asks anonymous visitors to log in', async ({ browser }) => {
    // browser.newContext() inherits the config's storageState, so explicitly start empty.
    const anonymous = await browser.newContext({ baseURL: umbracoUrl, storageState: { cookies: [], origins: [] } });
    const page = await anonymous.newPage();

    const response = await page.goto(`/umbraco/preview?id=${homeKey}`);

    expect(response?.status()).toBe(401);
    await expect(page.getByRole('heading', { name: 'Authentication Required' })).toBeVisible();
    await expect(page.locator('iframe')).toHaveCount(0);
    await anonymous.close();
  });

  test('handshake and Delivery API reject forged tokens', async ({ request }) => {
    const check = await request.get(`/api/custompreviewapi/check?key=${crypto.randomUUID()}&id=-1`);
    expect(check.status()).toBe(401);

    const forged = await request.get(`/umbraco/delivery/api/v2/content/item/${homeKey}`, {
      headers: { 'Api-Key': deliveryApiKey, Preview: 'true', 'X-UMB-PREVIEW': crypto.randomUUID() },
    });
    expect(forged.status()).toBe(403);
  });
});
