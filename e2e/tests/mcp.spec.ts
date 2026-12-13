import { createHash, randomBytes } from 'node:crypto';
import { createServer, type Server } from 'node:http';
import { expect, test, type BrowserContext, type Page } from '@playwright/test';
import { googleClaims, JWT_PATTERN, signInThroughMock } from './helpers';

// S9 in the browser, told after housekeeping.spec.ts (it needs the family): an MCP client registers itself, the Owner signs in, reads what the application tells them and
// connects it, the client buys a token and calls /mcp, the browser never sees a token, the SPA works under the content security policy, and Account → Connected apps cuts the client off.
test.describe.configure({ mode: 'serial' });

const OWNER = { subject: 'google-admin-1', claims: googleClaims('admin@e2e.test', 'Admin Owner') };
const REDIRECT = 'http://127.0.0.1:4599/callback';
const ORIGIN = 'http://localhost:5381';

let context: BrowserContext;
let page: Page;
let callbackServer: Server;
let clientId = '';
let accessToken = '';
const cspViolations: string[] = [];
const bodies: string[] = [];

const base64Url = (bytes: Buffer) => bytes.toString('base64url');

function pkce() {
  const verifier = base64Url(randomBytes(32));
  return { verifier, challenge: base64Url(createHash('sha256').update(verifier).digest()) };
}

function authorizeUrl(challenge: string, state: string) {
  const query = new URLSearchParams({
    client_id: clientId,
    redirect_uri: REDIRECT,
    response_type: 'code',
    scope: 'finance.read finance.write offline_access',
    state,
    code_challenge: challenge,
    code_challenge_method: 'S256',
    resource: `${ORIGIN}/mcp`
  });
  return `/oauth/authorize?${query}`;
}

async function callMcp(token: string, method: string, params: object = {}) {
  return page.request.post('/mcp', {
    headers: {
      authorization: `Bearer ${token}`,
      accept: 'application/json, text/event-stream',
      'content-type': 'application/json'
    },
    data: { jsonrpc: '2.0', id: 1, method, params }
  });
}

test.beforeAll(async ({ browser }) => {
  // The app's service worker would sit between the page and the route below (a redirect to another origin escapes Playwright's interception then).
  context = await browser.newContext({ serviceWorkers: 'block' });
  page = await context.newPage();
  page.on('console', (message) => {
    if (/content security policy/i.test(message.text())) cspViolations.push(message.text());
  });
  page.on('response', async (response) => {
    const type = response.headers()['content-type'] ?? '';
    if (response.url().startsWith(ORIGIN) && /json|html|text/.test(type))
      bodies.push(await response.text().catch(() => ''));
  });
  // The client's redirect target: a real listener (a redirect from the application escapes Playwright's request interception), so the test only needs to see where the browser was sent.
  callbackServer = createServer((_, response) => response.end('client callback'));
  await new Promise<void>((resolve) => callbackServer.listen(4599, '127.0.0.1', resolve));
});

test.afterAll(async () => {
  await context.close();
  await new Promise((resolve) => callbackServer.close(resolve));
});

test('a client registers itself with dynamic registration', async () => {
  const response = await page.request.post('/oauth/register', {
    data: {
      client_name: 'E2E Claude',
      redirect_uris: [REDIRECT],
      token_endpoint_auth_method: 'none',
      grant_types: ['authorization_code', 'refresh_token'],
      response_types: ['code'],
      scope: 'finance.read finance.write offline_access'
    }
  });
  expect(response.status()).toBe(201);
  clientId = ((await response.json()) as { client_id: string }).client_id;
  expect(clientId).toMatch(/^mcp-/);
});

test('the protocol documents are public and name the same origin', async () => {
  const resource = await page.request.get('/.well-known/oauth-protected-resource/mcp');
  expect(resource.status()).toBe(200);
  expect(((await resource.json()) as { resource: string }).resource).toBe(`${ORIGIN}/mcp`);

  const challenge = await page.request.post('/mcp', {
    data: {},
    headers: { accept: 'application/json, text/event-stream' }
  });
  expect(challenge.status()).toBe(401);
  expect(challenge.headers()['www-authenticate']).toContain('resource_metadata=');
});

test('the owner signs in, sees an unverified application, and the SPA runs under the content security policy', async () => {
  const { challenge } = pkce();
  await page.goto(authorizeUrl(challenge, 'state-sign-in'));
  await expect(page).toHaveURL(/\/login\?returnUrl=/);
  await signInThroughMock(page, 'Continue with Google', OWNER.subject, OWNER.claims);

  await expect(page).toHaveURL(/\/consent\?request=/);
  await expect(page.getByText('Unverified application')).toBeVisible();
  await expect(page.getByText('E2E Claude')).toBeVisible();
  await expect(page.getByText('127.0.0.1').first()).toBeVisible();
  await expect(page.getByText('Casa E2E')).toBeVisible();

  const html = await page.request.get('/consent');
  const policy = html.headers()['content-security-policy'] ?? '';
  expect(policy).toContain("script-src 'self'");
  expect(policy).toContain("frame-ancestors 'none'");
  expect(cspViolations).toEqual([]);
});

test('cancelling sends the client back with access_denied and its own state', async () => {
  await page.getByRole('button', { name: 'Cancel' }).click();
  await page.waitForURL(/127\.0\.0\.1:4599\/callback\?/);
  const url = new URL(page.url());
  expect(url.searchParams.get('error')).toBe('access_denied');
  expect(url.searchParams.get('state')).toBe('state-sign-in');
  expect(url.searchParams.get('code')).toBeNull();
});

test('allowing issues a code that buys an audience-bound token; the browser sees no token', async () => {
  const { verifier, challenge } = pkce();
  await page.goto(authorizeUrl(challenge, 'state-allow'));
  await expect(page).toHaveURL(/\/consent\?request=/);
  await page.getByRole('button', { name: 'Allow' }).click();
  await page.waitForURL(/127\.0\.0\.1:4599\/callback\?/);

  const url = new URL(page.url());
  expect(url.searchParams.get('state')).toBe('state-allow');
  expect(url.searchParams.get('iss')).toBe(`${ORIGIN}/`);
  const code = url.searchParams.get('code');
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
  accessToken = ((await token.json()) as { access_token: string }).access_token;

  // Nothing the application sent the browser while signing in and consenting held a token.
  expect(bodies.some((body) => JWT_PATTERN.test(body))).toBe(false);
  expect(cspViolations).toEqual([]);
});

test('the token works on /mcp, and only there', async () => {
  const list = await callMcp(accessToken, 'tools/list');
  expect(list.status()).toBe(200);
  const text = await list.text();
  expect(text).toContain('search_transactions');
  expect(text).toContain('apply_change_set');

  const rest = await page.request.get('/api/members', { headers: { authorization: `Bearer ${accessToken}` } });
  expect(rest.status()).toBe(401);
  expect(await rest.text()).toContain('bearer-not-accepted');
});

test('Account → Connected apps lists the client, and disconnecting cuts it off at once', async () => {
  await page.goto('/account');
  await expect(page.getByText('E2E Claude')).toBeVisible();
  await expect(page.getByText('Unverified').first()).toBeVisible();
  await expect(page.getByText('Connected apps', { exact: true })).toBeVisible();

  await page.getByRole('button', { name: 'Disconnect' }).click();
  await expect(page.getByText('E2E Claude')).toHaveCount(0);

  const after = await callMcp(accessToken, 'tools/list');
  expect(after.status()).toBe(401);
  expect(cspViolations).toEqual([]);
});
