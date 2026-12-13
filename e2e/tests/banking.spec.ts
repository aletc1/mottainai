import { expect, test, type BrowserContext, type Page } from './fixtures';
import { googleClaims, signInThroughMock } from './helpers';

// One story, told after auth.spec.ts (Playwright runs the files in name order with a single worker): the family Owner that spec created sets up a connector, connects a (fake) bank, sees the imported movements and syncs again. The bank is a fake Enable Banking
// whose page is served from 127.0.0.1, a different SITE from the application on localhost, so the redirect back is a real cross-site navigation.
test.describe.configure({ mode: 'serial' });

// The platform administrator who owns the family auth.spec.ts created: there can be only one administrator, so this story continues that family.
const OWNER = { subject: 'google-admin-1', claims: googleClaims('admin@e2e.test', 'Admin Owner') };
const BANK_ORIGIN = 'http://127.0.0.1:5382';

let context: BrowserContext;
let page: Page;
let connectionPath = '';
const callbackRequests: { url: string; site: string | undefined }[] = [];

test.beforeAll(async ({ browser }) => {
  context = await browser.newContext({ acceptDownloads: true });
  page = await context.newPage();
  page.on('request', (request) => {
    if (request.url().includes('/banking/callback')) {
      callbackRequests.push({ url: request.url(), site: undefined });
      void request.allHeaders().then((headers) => {
        callbackRequests[callbackRequests.length - 1].site = headers['sec-fetch-site'];
      });
    }
  });
});

test.afterAll(async () => {
  await context.close();
});

test('the Owner signs in', async () => {
  await page.goto('/login');
  await signInThroughMock(page, 'Continue with Google', OWNER.subject, OWNER.claims);
  await expect(page.getByRole('link', { name: 'Connectors' }).first()).toBeVisible();
});

test('the connector wizard: name, key in the vault, Control Panel instructions, Application ID', async () => {
  await page.getByRole('link', { name: 'Connectors' }).first().click();
  await page.getByRole('link', { name: 'New connector' }).click();
  await page.getByLabel('Name', { exact: true }).fill('Mi conector');
  await page.getByRole('button', { name: 'Continue' }).click();

  await page.getByRole('button', { name: /Generate the key/ }).click();
  await expect(page.getByText('Register the connector in Enable Banking', { exact: true })).toBeVisible();

  // The public certificate downloads, and the redirect URL to register is shown with a copy button.
  const download = page.waitForEvent('download');
  await page.getByRole('link', { name: /Download certificate/ }).click();
  const file = await download;
  const path = await file.path();
  const { readFileSync } = await import('node:fs');
  expect(readFileSync(path, 'utf8')).toContain('BEGIN CERTIFICATE');
  await expect(page.getByLabel('Redirect URL')).toHaveValue('http://localhost:5381/banking/callback');

  // A wrong id is explained; the right one activates the connector.
  await page.getByLabel('Application ID').fill('   ');
  await expect(page.getByRole('button', { name: 'Validate' })).toBeDisabled();
  await page.getByLabel('Application ID').fill('e2e-application-1');
  await page.getByRole('button', { name: 'Validate' }).click();
  await expect(page.getByText('is active: Enable Banking accepted the application')).toBeVisible();
});

test('connecting a bank: the redirect from another site still carries the session, and the first import runs', async () => {
  await page.getByRole('link', { name: 'Connect a bank' }).click();
  await page.getByRole('button', { name: 'Mock ASPSP' }).click();
  await page.getByRole('button', { name: 'Continue to Mock ASPSP' }).click();

  // The fake bank, on another site.
  await page.waitForURL(`${BANK_ORIGIN}/bank**`);
  await page.getByRole('link', { name: 'Authorise' }).click();

  // Back in the application, signed in, on the connection page: no login in between.
  await page.waitForURL(/localhost:5381\/banks\/[0-9a-f-]{36}$/);
  connectionPath = new URL(page.url()).pathname;
  await expect(page.getByRole('heading', { name: 'Mock ASPSP' })).toBeVisible();
  expect(callbackRequests.at(-1)?.site).toBe('cross-site');
  expect(page.url()).not.toMatch(/code=|state=/);

  // The page refreshes by itself while the import runs.
  await expect(page.getByText('Succeeded').first()).toBeVisible({ timeout: 60_000 });
  await expect(page.getByRole('cell', { name: '55', exact: true }).first()).toBeVisible();
});

test('the account is named and shows its balance, and its movements can be searched and opened', async () => {
  await page.goto(connectionPath);
  await page.getByRole('button', { name: 'Edit' }).click();
  await page.getByLabel('Name', { exact: true }).fill('Nómina');
  await page.getByLabel('Holder').selectOption({ label: 'Me' });
  await page.getByRole('button', { name: 'Save' }).click();
  // The editor closes only when the save succeeded: leaving before that cancels the request and the name is lost.
  await expect(page.getByRole('button', { name: 'Save' })).toBeHidden();

  await page.getByRole('link', { name: 'Accounts' }).first().click();
  // The connection page also lists the account's name (in its import results) and stays on screen for a moment after the address
  // changes: the URL is not enough. Wait for a control that only the Accounts page has before looking for the name.
  const monthlySummary = page.getByRole('button', { name: 'Monthly summary' });
  await expect(monthlySummary).toBeVisible();
  await expect(page.getByText('Nómina')).toBeVisible();
  await expect(page.getByText(/DKK/).first()).toBeVisible();
  await monthlySummary.click();
  await expect(page.getByText('Booked movements', { exact: true })).toBeVisible();

  await page.getByRole('link', { name: 'Movements' }).click();
  await expect(page.getByText('55 movements')).toBeVisible();
  await page.getByRole('row').nth(1).click();
  const drawer = page.getByRole('dialog', { name: 'Movement detail' });
  await expect(drawer).toBeVisible();
  // Mapped fields only: the bank's raw payload is not there.
  await expect(drawer).not.toContainText('{');
  await page.keyboard.press('Escape');
  await expect(drawer).toBeHidden();

  await page.getByLabel('Search').fill('zzz-no-such-text');
  await page.keyboard.press('Enter');
  await expect(page.getByText('Nothing matches these filters.')).toBeVisible();
});

test('Sync now imports nothing twice', async () => {
  await page.goto('/banks');
  const accepted = page.waitForResponse((response) => response.url().endsWith('/sync'));
  await page.getByRole('button', { name: 'Sync now' }).click();
  expect((await accepted).status()).toBe(202);

  // The connection page lists the runs: the manual one finishes too, and brings no new movement.
  await page.goto(connectionPath);
  await expect(page.getByText(/Manual · started/)).toBeVisible();
  await expect(page.locator('p', { hasText: /Manual · started/ })).toContainText('Succeeded', { timeout: 60_000 });
  await page.goto('/transactions');
  await expect(page.getByText('55 movements')).toBeVisible();
});

test('a redirect that reaches a browser with no session is finished after signing in, with nothing in the address bar', async ({
  browser
}) => {
  await page.goto('/banks');
  await page.getByRole('button', { name: 'Reconnect' }).click();
  await page.waitForURL(`${BANK_ORIGIN}/bank**`);
  const authorise = await page.getByRole('link', { name: 'Authorise' }).getAttribute('href');

  // The bank's app opens another browser: no cookie at all.
  const other = await browser.newContext();
  const stranger = await other.newPage();
  await stranger.goto(authorise!);
  await expect(stranger).toHaveURL(/\/login\?returnUrl=%2Fbanks%2Ffinish/);
  expect(stranger.url()).not.toMatch(/code=|state=/);

  await signInThroughMock(stranger, 'Continue with Google', OWNER.subject, OWNER.claims);
  await stranger.waitForURL(new RegExp(`localhost:5381${connectionPath}$`));
  expect(stranger.url()).not.toMatch(/code=|state=/);
  expect(await stranger.evaluate(() => Object.keys(sessionStorage))).toEqual([]);
  await expect(stranger.getByRole('heading', { name: 'Mock ASPSP' })).toBeVisible();
  await other.close();
});

// The fake bank can be told to refuse, which is how a real one behaves when a limit is hit or the consent has run out (S7).
const setBankMode = (mode: 'ok' | 'rate-limit' | 'expired') => page.request.post(`${BANK_ORIGIN}/__mode?m=${mode}`);

test('a bank that says "too many requests" shows the connection as rate-limited, and nothing needs attention yet', async () => {
  await setBankMode('rate-limit');
  await page.goto('/banks');
  const accepted = page.waitForResponse((response) => response.url().endsWith('/sync'));
  await page.getByRole('button', { name: 'Sync now' }).click();
  expect((await accepted).status()).toBe(202);

  await page.goto(connectionPath);
  await expect(page.getByText(/Rate-limited, retry/).first()).toBeVisible({ timeout: 60_000 });
  // One failure is a wait, not a problem: the banner stays empty.
  await expect(page.getByLabel('Needs attention')).toHaveCount(0);
});

test('an expired consent shows the attention banner on every page and offers to reconnect', async () => {
  await setBankMode('expired');
  await page.goto(connectionPath);
  await page.getByRole('button', { name: 'Sync now' }).click();

  await expect(page.getByText('Expired').first()).toBeVisible({ timeout: 60_000 });
  await page.goto('/transactions');
  const banner = page.getByLabel('Needs attention');
  await expect(banner).toContainText('needs to be reconnected');
  await banner.getByRole('link', { name: 'Reconnect' }).click();
  await expect(page).toHaveURL(new RegExp(`${connectionPath}$`));
  await setBankMode('ok');
});
