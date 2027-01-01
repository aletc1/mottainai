import AxeBuilder from '@axe-core/playwright';
import { createHash, randomBytes } from 'node:crypto';
import { createServer, type Server } from 'node:http';
import { expect, test, type BrowserContext, type Page } from './fixtures';
import { googleClaims, signInThroughMock } from './helpers';

// INV-2 in the browser, told after market.spec.ts (it needs the loaded catalogue and the family): the empty "Claude's analysis" block teaches the instruction to copy; Claude
// (a client registered here, connected with the market scopes through the real consent screen) saves analyses over /mcp; the page shows them with their versions and the explorer
// marks the card; a member deletes them. Nothing creates an analysis except /mcp. The analysis texts are invented.
test.describe.configure({ mode: 'serial' });

const OWNER = { subject: 'google-admin-1', claims: googleClaims('admin@e2e.test', 'Admin Owner') };
const REDIRECT = 'http://127.0.0.1:4598/callback';
const ORIGIN = 'http://localhost:5381';
const KEY = 'XX0000000001';
const INJECTION = '<img src=x onerror="window.__pwned=1"> **not bold when it is a tag**';

let context: BrowserContext;
let page: Page;
let callbackServer: Server;
let clientId = '';
let accessToken = '';

const base64Url = (bytes: Buffer) => bytes.toString('base64url');

async function expectAccessible(target: Page) {
  const results = await new AxeBuilder({ page: target })
    .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa'])
    .analyze();
  const bad = results.violations.filter((v) => v.impact === 'serious' || v.impact === 'critical');
  expect(
    bad.map((v) => `${v.id} (${v.impact}): ${v.nodes.map((n) => n.target.join(' ')).join(' | ')}`),
    'accessibility violations'
  ).toEqual([]);
}

async function callTool(name: string, args: object) {
  const response = await page.request.post('/mcp', {
    headers: {
      authorization: `Bearer ${accessToken}`,
      accept: 'application/json, text/event-stream',
      'content-type': 'application/json'
    },
    data: { jsonrpc: '2.0', id: 1, method: 'tools/call', params: { name, arguments: args } }
  });
  expect(response.status()).toBe(200);
  // The answer is a server-sent event whose data line is the JSON-RPC message; the tool's own result is JSON text inside it.
  const line = (await response.text()).split('\n').find((l) => l.startsWith('data:'));
  const result = JSON.parse(line!.slice(5)).result as { isError?: boolean; content: { text: string }[] };
  return { isError: result.isError === true, payload: JSON.parse(result.content[0].text) as Record<string, unknown> };
}

const sections = (version: number) => ({
  summary: `A made-up energy company, version ${version}.`,
  performanceAndRisk: `Up in the last years (invented figures).\n\n- volatile\n- cyclical`,
  whatToWatch: INJECTION
});

test.beforeAll(async ({ browser }) => {
  context = await browser.newContext({
    serviceWorkers: 'block',
    viewport: { width: 1280, height: 900 },
    permissions: ['clipboard-read', 'clipboard-write']
  });
  page = await context.newPage();
  callbackServer = createServer((_, response) => response.end('client callback'));
  await new Promise<void>((resolve) => callbackServer.listen(4598, '127.0.0.1', resolve));
});

test.afterAll(async () => {
  await context.close();
  await new Promise((resolve) => callbackServer.close(resolve));
});

test('with no analysis, the block gives the instruction to ask Claude, and copies it', async () => {
  await page.goto('/login');
  await signInThroughMock(page, 'Continue with Google', OWNER.subject, OWNER.claims);
  await expect(page.getByRole('link', { name: 'Administration' }).first()).toBeVisible();

  await page.goto(`/market/${KEY}`);
  await expect(page.getByRole('heading', { name: 'Claude’s analysis' })).toBeVisible();
  await expect(page.getByText(/There is no analysis yet/)).toBeVisible();
  const instruction = page.getByLabel('Instruction to ask Claude');
  await expect(instruction).toHaveValue(`Analyze ALFA ENERGIA SA (${KEY}) with Mottainai`);
  await page.getByRole('button', { name: 'Copy instruction' }).click();
  await expect(page.getByRole('button', { name: 'Copied' })).toBeVisible();
  expect(await page.evaluate(() => navigator.clipboard.readText())).toBe(
    `Analyze ALFA ENERGIA SA (${KEY}) with Mottainai`
  );
  await expect(page.getByRole('link', { name: 'Account → Connected apps' })).toBeVisible();
  await expectAccessible(page);

  // Cards without an analysis carry no mark.
  await page.goto(`/market?q=${KEY}`);
  await expect(page.getByRole('link', { name: /ALFA ENERGIA/i })).toBeVisible();
  await expect(page.getByText(/Analysed/)).toHaveCount(0);
});

test('Claude connects with the market scopes through the consent screen, with market access that can be unticked', async () => {
  const registration = await page.request.post('/oauth/register', {
    data: {
      client_name: 'E2E Market Claude',
      redirect_uris: [REDIRECT],
      token_endpoint_auth_method: 'none',
      grant_types: ['authorization_code', 'refresh_token'],
      response_types: ['code'],
      scope: 'finance.read finance.write market.read investment.write offline_access'
    }
  });
  expect(registration.status()).toBe(201);
  clientId = ((await registration.json()) as { client_id: string }).client_id;

  const verifier = base64Url(randomBytes(32));
  const challenge = base64Url(createHash('sha256').update(verifier).digest());
  const query = new URLSearchParams({
    client_id: clientId,
    redirect_uri: REDIRECT,
    response_type: 'code',
    scope: 'finance.read finance.write market.read investment.write offline_access',
    state: 'state-market',
    code_challenge: challenge,
    code_challenge_method: 'S256',
    resource: `${ORIGIN}/mcp`
  });
  await page.goto(`/oauth/authorize?${query}`);
  await expect(page).toHaveURL(/\/consent\?request=/);

  const market = page.getByLabel(/Read market information/);
  const save = page.getByLabel(/Save investment analyses for your family/);
  await expect(market).toBeChecked();
  await expect(save).toBeChecked();
  // Saving needs reading: without market access the saving box cannot stay ticked.
  await market.uncheck();
  await expect(save).toBeDisabled();
  await expect(save).not.toBeChecked();
  await market.check();
  await expect(save).toBeEnabled();
  await expect(save).toBeChecked();
  await expectAccessible(page);

  await page.getByRole('button', { name: 'Allow' }).click();
  await page.waitForURL(/127\.0\.0\.1:4598\/callback\?/);
  const code = new URL(page.url()).searchParams.get('code');
  expect(code).toBeTruthy();
  const token = await page.request.post('/oauth/token', {
    form: {
      grant_type: 'authorization_code',
      code: code!,
      redirect_uri: REDIRECT,
      client_id: clientId,
      code_verifier: verifier
    }
  });
  expect(token.status()).toBe(200);
  const body = (await token.json()) as { access_token: string; scope: string };
  accessToken = body.access_token;
  expect(body.scope.split(' ')).toEqual(expect.arrayContaining(['finance.read', 'market.read', 'investment.write']));
});

test('the connection lists the market tools and saves two versions; nothing else in the app can', async () => {
  const list = await page.request.post('/mcp', {
    headers: {
      authorization: `Bearer ${accessToken}`,
      accept: 'application/json, text/event-stream',
      'content-type': 'application/json'
    },
    data: { jsonrpc: '2.0', id: 1, method: 'tools/list', params: {} }
  });
  const text = await list.text();
  for (const tool of [
    'search_instruments',
    'get_instrument',
    'get_price_history',
    'simulate_investment',
    'get_saved_analysis',
    'save_instrument_analysis'
  ]) {
    expect(text).toContain(tool);
  }

  for (const version of [1, 2]) {
    const answer = await callTool('save_instrument_analysis', {
      key: KEY,
      language: 'en',
      sections: sections(version)
    });
    expect(answer.isError).toBe(false);
    expect(answer.payload.version).toBe(version);
  }

  // The app has no way to write one.
  const csrf = (await (
    await page.request.get('/auth/csrf', { headers: { 'x-mottainai-request': '1', origin: ORIGIN } })
  ).json()) as {
    token: string;
  };
  const attempt = await page.request.post(`/api/market/instruments/${KEY}/analysis`, {
    headers: { 'x-mottainai-request': '1', 'x-xsrf-token': csrf.token, origin: ORIGIN },
    data: { language: 'en', sections: sections(3) }
  });
  expect([404, 405]).toContain(attempt.status());
});

test('the page shows the analysis as text, with who saved it, its versions and the explorer mark', async () => {
  await page.goto(`/market/${KEY}`);
  await expect(page.getByRole('heading', { name: 'Claude’s analysis' })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Summary' })).toBeVisible();
  await expect(page.getByText('A made-up energy company, version 2.')).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Performance and risk' })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'What to watch' })).toBeVisible();
  await expect(page.getByText(/Saved by Admin Owner with mcp-/).first()).toBeVisible();
  await expect(page.getByText(/App data from \d{1,2}\/\d{1,2}\/\d{4}/)).toBeVisible();
  await expect(page.getByText(/Text written by Claude at.*General information, not advice/)).toBeVisible();
  await expect(page.getByText('volatile')).toBeVisible();

  // What Claude wrote is text: the tag is shown, not run.
  await expect(page.getByText(/<img src=x onerror=/)).toBeVisible();
  expect(await page.evaluate(() => (window as unknown as { __pwned?: number }).__pwned)).toBeUndefined();
  await expect(page.locator('img[src="x"]')).toHaveCount(0);

  await expect(page.getByRole('button', { name: /Version 1/ })).toBeVisible();
  await page.getByRole('button', { name: /Version 1/ }).click();
  await expect(page.getByText('A made-up energy company, version 1.')).toBeVisible();
  await expect(page.getByText('You are viewing version 1.')).toBeVisible();
  await page.getByRole('button', { name: 'Back to the latest' }).click();
  await expect(page.getByText('A made-up energy company, version 2.')).toBeVisible();
  await expectAccessible(page);

  await page.goto(`/market?q=${KEY}`);
  await expect(page.getByText(/^Analysed \d{1,2}\/\d{1,2}\/\d{4}$/)).toBeVisible();
});

test('any member deletes a version, after being asked; the block is empty again when none is left', async () => {
  await page.goto(`/market/${KEY}`);
  await page.getByRole('button', { name: 'Delete' }).click();
  await expect(page.getByRole('dialog', { name: 'Delete version 2?' })).toBeVisible();
  await page.getByRole('button', { name: 'Cancel' }).click();
  await expect(page.getByText('A made-up energy company, version 2.')).toBeVisible();

  await page.getByRole('button', { name: 'Delete' }).click();
  await page.getByRole('button', { name: 'Delete it' }).click();
  await expect(page.getByText('A made-up energy company, version 1.')).toBeVisible();

  await page.getByRole('button', { name: 'Delete' }).click();
  await page.getByRole('button', { name: 'Delete it' }).click();
  await expect(page.getByText(/There is no analysis yet/)).toBeVisible();

  const saved = await callTool('get_saved_analysis', { key: KEY });
  expect(saved.payload.analysis).toBeNull();
  await page.goto(`/market?q=${KEY}`);
  await expect(page.getByText(/Analysed/)).toHaveCount(0);

  // Leave the connected apps as this spec found them: mcp.spec.ts, which comes next, expects its own client to be the only one.
  await page.goto('/account');
  await page.getByRole('button', { name: 'Disconnect' }).click();
  await expect(page.getByText('E2E Market Claude')).toHaveCount(0);
});
