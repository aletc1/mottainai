import { expect, test, type Browser, type BrowserContext, type Page } from '@playwright/test';
import { expectSignedOut, googleClaims, JWT_PATTERN, microsoftClaims, signInThroughMock } from './helpers';

const FAMILY = 'Casa E2E';
const ADMIN = { subject: 'google-admin-1', claims: googleClaims('admin@e2e.test', 'Admin Owner') };
const WIFE = {
  subject: 'ms-wife-1',
  claims: microsoftClaims('00000000-0000-0000-0000-00000000aaaa', 'wife@e2e.test', 'Wife Member')
};

// One story: the administrator signs in, creates the family, invites a second person, who accepts with her own provider.
test.describe.configure({ mode: 'serial' });

let adminContext: BrowserContext;
let wifeContext: BrowserContext;
let admin: Page;
let wife: Page;
let invitationLink = '';

// Everything the app's own origin sends to a browser while signing in, to prove no token is among it.
const bodies: string[] = [];
function recordBodies(page: Page) {
  page.on('response', async (response) => {
    const type = response.headers()['content-type'] ?? '';
    if (response.url().startsWith('http://localhost:5381') && /json|html|text/.test(type)) {
      bodies.push(await response.text().catch(() => ''));
    }
  });
}

async function newPage(browser: Browser) {
  const context = await browser.newContext();
  const page = await context.newPage();
  recordBodies(page);
  return { context, page };
}

test.beforeAll(async ({ browser }) => {
  ({ context: adminContext, page: admin } = await newPage(browser));
  ({ context: wifeContext, page: wife } = await newPage(browser));
});

test.afterAll(async () => {
  await adminContext.close();
  await wifeContext.close();
});

test('an account without an invitation is rejected with a friendly page, and nothing is created', async ({
  browser
}) => {
  const { context, page } = await newPage(browser);
  await page.goto('/');
  await expect(page).toHaveURL(/\/login$/);

  await signInThroughMock(
    page,
    'Continue with Google',
    'google-stranger',
    googleClaims('stranger@example.test', 'Stranger')
  );

  await expect(page).toHaveURL(/\/login\?error=not-invited/);
  await expect(page.getByText('This account has no invitation')).toBeVisible();
  await expectSignedOut(page);
  expect((await context.cookies()).some((cookie) => cookie.name === '__Host-mottainai')).toBe(false);
  await context.close();
});

test('the platform administrator signs in with Google and creates the family', async () => {
  await admin.goto('/members');
  await expect(admin).toHaveURL(/\/login\?returnUrl=%2Fmembers/);

  await signInThroughMock(admin, 'Continue with Google', ADMIN.subject, ADMIN.claims);

  // Back where they were going; a platform administrator with no family is not an Owner yet, so /members sends them home.
  await expect(admin.getByRole('heading', { name: 'Welcome' })).toBeVisible();
  await expect(admin.getByText('No family yet').first()).toBeVisible();

  await admin.getByRole('link', { name: 'Administration' }).first().click();
  await admin.getByLabel('Family name').fill(FAMILY);
  await admin.getByRole('radio', { name: 'Me', exact: true }).check();
  await admin.getByRole('button', { name: 'Create family' }).click();
  await expect(admin.getByText('and you are its Owner')).toBeVisible();

  await admin.getByRole('link', { name: 'Home' }).first().click();
  await expect(admin.getByRole('heading', { name: FAMILY })).toBeVisible();
});

test('the Owner invites her, and the link keeps its secret in the fragment', async () => {
  await admin.getByRole('link', { name: 'Members' }).first().click();
  await admin.getByLabel('E-mail (optional)').fill('wife@e2e.test');
  await admin.getByRole('button', { name: 'Create link' }).click();

  invitationLink = await admin.getByLabel('Invitation link').inputValue();
  expect(invitationLink).toMatch(/^http:\/\/localhost:5381\/invite#[\w-]{43}$/);
});

test('she accepts with her own provider (Microsoft) and sees the same family', async () => {
  await wife.goto(invitationLink);
  await expect(wife.getByText(`You are joining ${FAMILY} as Member`, { exact: false })).toBeVisible();

  await signInThroughMock(wife, 'Continue with Microsoft', WIFE.subject, WIFE.claims);

  await expect(wife.getByRole('heading', { name: FAMILY })).toBeVisible();
  // A Member does not manage members.
  await expect(wife.getByRole('link', { name: 'Members' })).toHaveCount(0);
  await wife.goto('/members');
  await expect(wife.getByRole('heading', { name: FAMILY })).toBeVisible();

  await admin.reload();
  await expect(admin.getByText('Wife Member').first()).toBeVisible();
});

test('the invitation cannot be used twice', async ({ browser }) => {
  const { context, page } = await newPage(browser);
  await page.goto(invitationLink);
  await expect(page.getByText('This invitation is not valid any more')).toBeVisible();
  await context.close();
});

test('no token ever reaches the browser: not in responses, not in storage, not in a readable cookie', async () => {
  for (const [name, page, context] of [
    ['admin', admin, adminContext],
    ['wife', wife, wifeContext]
  ] as const) {
    const evidence = await page.evaluate(async () => ({
      localStorage: Object.keys(localStorage),
      sessionStorage: Object.keys(sessionStorage),
      readableCookies: document.cookie,
      databases: (await indexedDB.databases()).map((db) => db.name),
      cachedUrls: (
        await Promise.all(
          (await caches.keys()).map(async (key) => (await (await caches.open(key)).keys()).map((r) => r.url))
        )
      ).flat()
    }));
    expect(evidence.localStorage, `${name} localStorage`).toEqual([]);
    expect(evidence.sessionStorage, `${name} sessionStorage`).toEqual([]);
    expect(evidence.readableCookies, `${name} document.cookie`).toBe('');
    expect(evidence.databases, `${name} IndexedDB`).toEqual([]);
    // The service worker caches the app shell only: never an API or auth response.
    expect(
      evidence.cachedUrls.filter((url) => /\/(api|auth)\//.test(url)),
      `${name} cache`
    ).toEqual([]);

    const cookies = await context.cookies();
    expect(cookies.map((c) => c.name).sort()).toContain('__Host-mottainai');
    for (const cookie of cookies) {
      expect(cookie.value, `${cookie.name} value`).not.toMatch(JWT_PATTERN);
    }
    const session = cookies.find((c) => c.name === '__Host-mottainai')!;
    expect(session).toMatchObject({ httpOnly: true, secure: true, sameSite: 'Lax', path: '/' });
  }

  expect(bodies.length).toBeGreaterThan(5);
  for (const body of bodies) {
    expect(body).not.toMatch(JWT_PATTERN);
    expect(body).not.toMatch(/access_token|id_token|refresh_token/);
  }
});

test('she links Google as a second way in, and the last method cannot be unlinked', async () => {
  await wife.getByRole('link', { name: 'Account', exact: true }).first().click();
  await expect(wife.getByText('The only method cannot be unlinked.')).toBeVisible();

  await wife.getByRole('button', { name: 'Link Google' }).click();
  await wife.waitForURL(/localhost:8099/);
  await wife.locator('input[name=username]').fill('google-wife-1');
  await wife.locator('textarea[name=claims]').fill(JSON.stringify(googleClaims('wife@e2e.test', 'Wife Member')));
  await wife.locator('input[type=submit]').click();

  await expect(wife).toHaveURL(/\/account$/);
  await expect(wife.getByText('Linked', { exact: true })).toHaveCount(2);
  await wife.getByRole('listitem').filter({ hasText: 'Microsoft' }).getByRole('button', { name: 'Unlink' }).click();
  await expect(wife.getByText('Linked', { exact: true })).toHaveCount(1);
  await expect(wife.getByRole('button', { name: 'Unlink' })).toBeDisabled();
});

test('signing out ends the session on the server', async () => {
  const sessionCookie = (await wifeContext.cookies()).find((c) => c.name === '__Host-mottainai')!.value;

  await wife.getByRole('button', { name: 'Sign out', exact: true }).click();
  await expect(wife).toHaveURL(/\/login$/);
  await expectSignedOut(wife);

  // Replaying the cookie from before logging out gets nothing: the session is revoked on the server, not just forgotten by the browser.
  const replay = await wifeContext.request.get('/auth/me', {
    headers: { cookie: `__Host-mottainai=${sessionCookie}` }
  });
  expect(replay.status()).toBe(401);
});

test('she signs in again as a returning member, with the provider she kept', async () => {
  await wife.goto('/');
  await signInThroughMock(wife, 'Continue with Google', 'google-wife-1', googleClaims('wife@e2e.test', 'Wife Member'));
  await expect(wife.getByRole('heading', { name: FAMILY })).toBeVisible();
});

test('removing a member signs them out at once', async () => {
  await admin.getByRole('link', { name: 'Members' }).first().click();
  const row = admin.getByRole('listitem').filter({ hasText: 'Wife Member' });
  await row.getByRole('button', { name: 'Remove' }).click();
  await row.getByRole('button', { name: 'Confirm removal' }).click();
  await expect(admin.getByText('Wife Member')).toHaveCount(0);

  // Her very next request is refused.
  const response = await wife.request.get('/api/members');
  expect(response.status()).toBe(401);
  await wife.goto('/');
  await expect(wife).toHaveURL(/\/login/);
});
