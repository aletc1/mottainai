import AxeBuilder from '@axe-core/playwright';
import { expect, test, type Browser, type BrowserContext, type Page } from './fixtures';
import { googleClaims, signInThroughMock } from './helpers';

// The S10 story, told last (the file name sorts after the others): the Owner, with the history banking.spec imported and the Housekeeping scenario
// housekeeping.spec left, opens the app on a phone and on a laptop, reads the year against what the API's own rows say, drills from a top-level
// category down to the movements, opens the evolution of Housekeeping split into Salary and Taxes, and checks that the period and the holder live in
// the address. Every page is scanned with axe (no serious or critical violation) and screenshotted for the pull request.
test.describe.configure({ mode: 'serial' });

const OWNER = { subject: 'google-admin-1', claims: googleClaims('admin@e2e.test', 'Admin Owner') };
const MOBILE = { width: 375, height: 812 };
const DESKTOP = { width: 1280, height: 900 };
// The fake bank's movements are all of 2021.
const YEAR = '2021';

interface Movement {
  amount: number;
  currency: string;
  status: string;
  movementType: string;
  categoryId: string | null;
  categoryPath: string | null;
}
interface TreeNode {
  id: string;
  path: string;
  key: string | null;
  /** The kind of the root of its tree. */
  kind: string | null;
}

let desktopContext: BrowserContext;
let desktop: Page;
let movements: Movement[] = [];
let categories: TreeNode[] = [];
let housekeepingId = '';
let salaryId = '';
let taxesId = '';

const sum = (rows: Movement[]) => Math.round(rows.reduce((total, m) => total + m.amount, 0) * 100) / 100;

/** The amount as the screens write it: the same Intl call, in the browser. */
const money = (page: Page, amount: number) =>
  page.evaluate(
    (value) =>
      new Intl.NumberFormat('es-ES', { style: 'currency', currency: 'DKK', useGrouping: 'always' }).format(value),
    amount
  );

async function loadMovements(page: Page): Promise<Movement[]> {
  const all: Movement[] = [];
  for (let n = 1; ; n++) {
    const response = await page.request.get(`/api/transactions?page=${n}&pageSize=200`);
    const body = (await response.json()) as { items: Movement[]; total: number };
    all.push(...body.items);
    if (all.length >= body.total || body.items.length === 0) return all;
  }
}

async function phone(browser: Browser, userAgent?: string): Promise<{ context: BrowserContext; page: Page }> {
  const context = await browser.newContext({
    viewport: MOBILE,
    deviceScaleFactor: 2,
    isMobile: true,
    hasTouch: true,
    userAgent
  });
  const page = await context.newPage();
  // The same person on another device: its own sign-in through the mock provider.
  await page.goto('/login');
  await signInThroughMock(page, 'Continue with Google', OWNER.subject, OWNER.claims);
  await expect(page.getByRole('navigation', { name: 'Main (mobile)' })).toBeVisible();
  return { context, page };
}

/** axe over the page as it is; only what a person would call serious or critical fails the run. */
async function expectAccessible(page: Page) {
  const results = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa']).analyze();
  const bad = results.violations.filter((v) => v.impact === 'serious' || v.impact === 'critical');
  expect(
    bad.map((v) => `${v.id} (${v.impact}): ${v.nodes.map((n) => n.target.join(' ')).join(' | ')}`),
    'accessibility violations'
  ).toEqual([]);
}

async function shot(page: Page, name: string) {
  await page.screenshot({ path: `screenshots/${name}.png`, fullPage: true });
}

/** Nothing sticks out sideways: on a phone a horizontal scroll is the first sign of a broken layout. */
async function expectNoHorizontalScroll(page: Page) {
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
  expect(overflow).toBeLessThanOrEqual(1);
}

test.beforeAll(async ({ browser }) => {
  desktopContext = await browser.newContext({ viewport: DESKTOP });
  desktop = await desktopContext.newPage();
});

test.afterAll(async () => {
  await desktopContext.close();
});

test('the Owner signs in and the Housekeeping categories are there', async () => {
  await desktop.goto('/login');
  await signInThroughMock(desktop, 'Continue with Google', OWNER.subject, OWNER.claims);
  await expect(desktop.getByRole('link', { name: 'Explore' }).first()).toBeVisible();

  const tree = (await (await desktop.request.get('/api/categories')).json()) as TreeNode[];
  categories = tree;
  housekeepingId = tree.find((n) => n.path === 'Housekeeping')!.id;
  salaryId = tree.find((n) => n.path === 'Housekeeping/Salary')!.id;
  taxesId = tree.find((n) => n.path === 'Housekeeping/Taxes')!.id;
  expect([housekeepingId, salaryId, taxesId].every(Boolean)).toBe(true);
});

test('both rules are applied to the history, so Housekeeping is Salary plus Taxes', async () => {
  // housekeeping.spec undid the taxes application at its end.
  const taxes = (await (await desktop.request.get('/api/rules')).json()) as { id: string; name: string }[];
  const rule = taxes.find((r) => r.name === 'Housekeeping taxes')!;
  await desktop.goto(`/rules/${rule.id}`);
  await desktop.getByRole('button', { name: 'Apply to history…' }).click();
  const dialog = desktop.getByRole('dialog', { name: 'Apply to history' });
  await dialog.getByRole('button', { name: /^Apply \d+ changes?$/ }).click();
  await expect(dialog).toBeHidden();

  movements = await loadMovements(desktop);
  const housekeeping = movements.filter((m) => m.categoryPath?.startsWith('Housekeeping/'));
  expect(housekeeping.some((m) => m.categoryPath === 'Housekeeping/Salary')).toBe(true);
  expect(housekeeping.some((m) => m.categoryPath === 'Housekeeping/Taxes')).toBe(true);
});

test('the home page reads the year from the address, and its four figures are the rows of the API added up', async () => {
  // The metric rules of docs/dashboard.md, written again from the API's own rows: booked, no internal transfers; income is the income categories,
  // spending the expense and refund ones (so a refund reduces it), savings are neither, and what has no category counts by sign.
  const counted = movements.filter((m) => m.status === 'Booked' && m.movementType !== 'InternalTransfer');
  let income = 0;
  let spending = 0;
  for (const m of counted) {
    const category = categories.find((c) => c.id === m.categoryId);
    const kind = !category || category.key === 'uncategorised' ? 'Uncategorised' : category.kind;
    if (kind === 'Income') income += m.amount;
    else if (kind === 'Expense' || kind === 'Refund') spending -= m.amount;
    else if (kind === 'Uncategorised') m.amount > 0 ? (income += m.amount) : (spending -= m.amount);
  }
  income = Math.round(income * 100) / 100;
  spending = Math.round(spending * 100) / 100;

  await desktop.goto(`/?p=${YEAR}`);
  await expect(desktop.getByRole('heading', { level: 2, name: new RegExp(`${YEAR}`) })).toBeVisible();
  await expect(desktop.getByRole('group', { name: 'Income' })).toContainText(await money(desktop, income));
  await expect(desktop.getByRole('group', { name: 'Spending' })).toContainText(await money(desktop, spending));
  await expect(desktop.getByRole('group', { name: 'Net savings' })).toContainText(
    await money(desktop, income - spending)
  );

  // The chart has a sentence and a table of the same numbers behind it.
  const figure = desktop.getByRole('figure', { name: 'Last 12 months' });
  await expect(figure).toBeVisible();
  await figure.getByRole('button', { name: 'Show table' }).click();
  await expect(figure.getByRole('table')).toBeVisible();
  await figure.getByRole('button', { name: 'Show chart' }).click();

  await expectAccessible(desktop);
  await shot(desktop, 'home-desktop');
});

test('the home page says where the money went, ranks spending and income, lists the biggest movements and the accounts, and a person adds a card', async () => {
  await desktop.goto(`/?p=${YEAR}`);

  // Where did the money go: the chart has a sentence, and the table behind it ends in the change in cash, which is the sum of every booked movement.
  await expect(desktop.getByRole('figure', { name: 'Where did the money go?' })).toBeVisible();
  const flow = desktop.getByRole('table', { name: /Where the money went/ });
  await expect(flow.getByRole('row', { name: /Income minus spending/ })).toBeVisible();
  const booked = movements.filter((m) => m.status === 'Booked');
  const change = Math.round(booked.reduce((sum, m) => sum + m.amount, 0) * 100) / 100;
  await expect(flow.getByRole('row', { name: /Change in cash/ })).toContainText(await money(desktop, change));

  // Spending and income are ranked apart, each with its total; the biggest movements and the accounts with their balances follow.
  await expect(desktop.getByText('Top spending categories')).toBeVisible();
  await expect(desktop.getByText('Top income sources')).toBeVisible();
  await expect(desktop.getByText('Biggest movements')).toBeVisible();
  await expect(desktop.getByText(/^Total in [A-Z]{3}$/)).toBeVisible();

  // A card of one's own: a title, a row with a category, saved, shown with its total and a link to its movements.
  await desktop.getByRole('button', { name: 'Add a card' }).click();
  const dialog = desktop.getByRole('dialog', { name: 'New card' });
  await dialog.getByLabel('Title').fill('Mi casa');
  await dialog.getByLabel('Label').fill('Housekeeping');
  await dialog.getByLabel('Category').selectOption({ label: 'Housekeeping' });
  await dialog.getByRole('button', { name: 'Save' }).click();
  await expect(dialog).toBeHidden();
  const card = desktop.getByRole('region', { name: 'Your cards' });
  // Exact: the table's screen-reader caption also starts with the title.
  await expect(card.getByText('Mi casa', { exact: true })).toBeVisible();
  await expect(card.getByRole('link', { name: 'Housekeeping' })).toHaveAttribute('href', new RegExp(`categoryId=${housekeepingId}`));
  await expectAccessible(desktop);

  // Deleting it takes a second confirmation, and leaves the movements alone.
  await card.getByRole('button', { name: 'Edit the card Mi casa' }).click();
  const editor = desktop.getByRole('dialog', { name: 'Edit card' });
  await editor.getByRole('button', { name: 'Delete this card' }).click();
  await editor.getByRole('button', { name: 'Yes, delete it' }).click();
  await expect(editor).toBeHidden();
  await expect(desktop.getByText('Mi casa')).toBeHidden();
  expect((await loadMovements(desktop)).length).toBe(movements.length);
});

test('the period and the holder are in the address: stepping, switching kind, a person, the joint accounts', async () => {
  await desktop.goto('/?p=2021-06');
  await desktop.getByRole('button', { name: 'Previous period' }).click();
  await expect(desktop).toHaveURL(/p=2021-05/);
  await desktop.getByLabel('Period type').selectOption('quarter');
  await expect(desktop).toHaveURL(/p=2021-Q2/);
  await desktop.getByLabel('Period type').selectOption('year');
  await expect(desktop).toHaveURL(new RegExp(`p=${YEAR}$|p=${YEAR}&`));

  // Whose money: the person who holds the accounts sees the family's figures; the joint accounts, which nobody opened, none.
  const me = (await (await desktop.request.get('/auth/me')).json()) as { user: { id: string } };
  const everyone = (await desktop.getByRole('group', { name: 'Spending' }).textContent()) ?? '';
  await desktop.getByLabel('Whose money').selectOption(me.user.id);
  await expect(desktop).toHaveURL(new RegExp(`h=${me.user.id}`));
  await expect(desktop.getByRole('group', { name: 'Spending' })).toHaveText(everyone);
  await desktop.getByLabel('Whose money').selectOption('joint');
  await expect(desktop).toHaveURL(/h=joint/);
  await expect(desktop.getByText('No movements in this period')).toBeVisible();

  // A link is the view: opening it in a fresh page shows the same thing, and navigating keeps the choice.
  const shared = await desktopContext.newPage();
  await shared.goto(`/explore?p=${YEAR}&h=joint`);
  await expect(shared.getByLabel('Whose money')).toHaveValue('joint');
  await expect(shared.getByLabel('Period type')).toHaveValue('year');
  await shared.getByRole('link', { name: 'Home' }).first().click();
  await expect(shared).toHaveURL(new RegExp(`p=${YEAR}&h=joint|h=joint&p=${YEAR}`));
  await shared.close();

  // A malformed address falls back to this month and the whole family, never to an error.
  await desktop.goto('/?p=nonsense&h=../../etc');
  await expect(desktop.getByLabel('Whose money')).toHaveValue('');
  await expect(desktop.getByLabel('Period type')).toHaveValue('month');
});

test('the explorer drills from a top-level category to the movements, and the bars add up', async () => {
  const salary = sum(movements.filter((m) => m.categoryPath === 'Housekeeping/Salary' && m.status === 'Booked'));
  const taxes = sum(movements.filter((m) => m.categoryPath === 'Housekeeping/Taxes' && m.status === 'Booked'));

  await desktop.goto(`/explore?p=${YEAR}`);
  const top = desktop.getByRole('list').filter({ has: desktop.getByRole('link', { name: /Housekeeping/ }) });
  await top.getByRole('link', { name: /Housekeeping/ }).click();
  await expect(desktop.getByRole('navigation', { name: 'Breadcrumb' })).toContainText('Housekeeping');

  // One level down: Salary and Taxes, each the amount of its own movements, and together the amount of the level above.
  const level = desktop.getByRole('list').filter({ has: desktop.getByRole('link', { name: /Salary/ }) });
  await expect(level.getByRole('link', { name: /Salary/ })).toContainText(await money(desktop, -salary));
  await expect(level.getByRole('link', { name: /Taxes/ })).toContainText(await money(desktop, -taxes));
  await expect(desktop.getByText(await money(desktop, -(salary + taxes))).first()).toBeVisible();
  await expectAccessible(desktop);
  await shot(desktop, 'explore-level-desktop');

  // The leaf is the movement list; its link opens the same filter in the transactions page.
  await level.getByRole('link', { name: /Salary/ }).click();
  await expect(desktop.getByRole('region', { name: 'Movements' })).toBeVisible();
  await expect(desktop.getByRole('region', { name: 'Movements' }).getByRole('listitem').first()).toBeVisible();
  await desktop.getByRole('link', { name: /See all \d+ movements|Open in the transactions list/ }).click();
  await expect(desktop).toHaveURL(new RegExp(`/transactions\\?.*categoryId=${salaryId}`));
  await expect(desktop.getByRole('button', { name: /Remove filter: Category: Housekeeping\/Salary/ })).toBeVisible();
  await expect(desktop.getByRole('button', { name: /Remove filter: Status: Booked/ })).toBeVisible();
  const count = movements.filter((m) => m.categoryPath === 'Housekeeping/Salary' && m.status === 'Booked').length;
  await expect(desktop.getByText(new RegExp(`^${count} movements?`))).toBeVisible();
});

test('the explorer switches to the treemap and to tags, with the overlap warning', async () => {
  await desktop.goto(`/explore?p=${YEAR}`);
  await desktop.getByRole('button', { name: 'Treemap' }).click();
  await expect(desktop.getByRole('figure')).toBeVisible();
  await desktop.getByRole('button', { name: 'Show table' }).click();
  await expect(desktop.getByRole('table')).toBeVisible();

  await desktop.getByRole('button', { name: 'Tags' }).click();
  await expect(desktop.getByText(/tag totals can overlap/)).toBeVisible();
});

test('the evolution of Housekeeping by year is split into Salary and Taxes, with a table that adds up', async () => {
  const salary = sum(movements.filter((m) => m.categoryPath === 'Housekeeping/Salary' && m.status === 'Booked'));
  const taxes = sum(movements.filter((m) => m.categoryPath === 'Housekeeping/Taxes' && m.status === 'Booked'));

  // The page opens by month; the years are one click (or `g=year`) away.
  await desktop.goto(`/categories/${housekeepingId}?p=${YEAR}`);
  await expect(desktop.getByRole('button', { name: 'By month' })).toHaveAttribute('aria-pressed', 'true');
  await desktop.getByRole('button', { name: 'By year' }).click();
  await expect(desktop).toHaveURL(/g=year/);
  const figure = desktop.getByRole('figure', { name: 'Housekeeping by year' });
  await expect(figure).toBeVisible();
  await expect(figure.getByText('Salary', { exact: true })).toBeVisible();
  await expect(figure.getByText('Taxes', { exact: true })).toBeVisible();

  const table = desktop.getByRole('table', { name: /Housekeeping by year/ });
  await expect(table.getByRole('columnheader', { name: 'Salary' })).toBeVisible();
  await expect(table.getByRole('columnheader', { name: 'Taxes' })).toBeVisible();
  const row = table.getByRole('row', { name: new RegExp(`^${YEAR}`) });
  await expect(row).toContainText(await money(desktop, -(salary + taxes)));
  await expect(row).toContainText(await money(desktop, -salary));
  await expect(row).toContainText(await money(desktop, -taxes));
  // The history covers part of 2021 only: the year is flagged and not compared.
  await expect(row.getByText('*')).toBeVisible();

  await desktop.getByRole('button', { name: 'By month' }).click();
  await expect(desktop).toHaveURL(/g=month/);

  // Any node is a search away.
  await desktop.getByLabel('Find a category or tag').fill('taxes');
  await desktop.getByRole('link', { name: /Housekeeping\/Taxes/ }).click();
  await expect(desktop).toHaveURL(new RegExp(`/categories/${taxesId}`));

  await desktop.goto(`/categories/${housekeepingId}?p=${YEAR}`);
  await expectAccessible(desktop);
  await shot(desktop, 'evolution-desktop');
});

test('on a phone: the bottom bar, the home page, the explorer and the evolution fit 375 px and are accessible', async ({
  browser
}) => {
  const { context, page } = await phone(browser);

  await page.goto(`/?p=${YEAR}`);
  await expect(page.getByRole('group', { name: 'Income' })).toBeVisible();
  const tabs = page.getByRole('navigation', { name: 'Main (mobile)' });
  await expect(tabs).toBeVisible();
  await expect(tabs.getByRole('link')).toHaveCount(4);
  await expect(page.getByRole('navigation', { name: 'Main', exact: true })).toBeHidden();
  await expectNoHorizontalScroll(page);
  await expectAccessible(page);
  await shot(page, 'home-mobile');

  // One hand: the period steps and the tabs are reachable, and "More" holds everything else.
  await page.getByRole('button', { name: 'Previous period' }).click();
  await expect(page).toHaveURL(/p=2020/);
  await tabs.getByRole('button', { name: 'More' }).click();
  const more = page.getByRole('dialog', { name: 'More' });
  await expect(more.getByRole('link', { name: 'Categories' })).toBeVisible();
  await expect(more.getByRole('button', { name: 'Sign out' })).toBeVisible();
  await expectAccessible(page);
  await page.keyboard.press('Escape');

  await page.goto(`/explore?p=${YEAR}&node=${housekeepingId}`);
  await expect(page.getByRole('navigation', { name: 'Breadcrumb' })).toContainText('Housekeeping');
  await expectNoHorizontalScroll(page);
  await expectAccessible(page);
  await shot(page, 'explore-level-mobile');

  await page.goto(`/categories/${housekeepingId}?p=${YEAR}&g=year`);
  await expect(page.getByRole('figure', { name: 'Housekeeping by year' })).toBeVisible();
  await expectNoHorizontalScroll(page);
  await expectAccessible(page);
  await shot(page, 'evolution-mobile');

  await page.goto(`/transactions?from=${YEAR}-01-01&to=${YEAR}-12-31&status=Booked`);
  await expect(page.getByRole('list', { name: 'Movements' })).toBeVisible(); // cards, not the wide table
  await expectNoHorizontalScroll(page);
  await expectAccessible(page);
  await shot(page, 'transactions-mobile');

  await page.goto('/accounts');
  await expect(
    page.getByRole('region', { name: 'Total balance' }).or(page.getByText('There are no accounts yet'))
  ).toBeVisible();
  await expectNoHorizontalScroll(page);
  await expectAccessible(page);
  await shot(page, 'accounts-mobile');

  await context.close();
});

test('the accounts show the total per currency and each account with its connection status', async () => {
  await desktop.goto('/accounts');
  const totals = desktop.getByRole('region', { name: 'Total balance' });
  await expect(totals).toBeVisible();
  await expect(totals).toContainText('Total in');
  await expect(desktop.getByText('Connected').first()).toBeVisible();
  await expectAccessible(desktop);
});

test('in dark mode, which the app follows from the device, the views stay legible: axe finds nothing serious', async ({
  browser
}) => {
  const context = await browser.newContext({ viewport: DESKTOP, colorScheme: 'dark' });
  const page = await context.newPage();
  await page.goto('/login');
  await signInThroughMock(page, 'Continue with Google', OWNER.subject, OWNER.claims);
  await expect(page.getByRole('link', { name: 'Explore' }).first()).toBeVisible();
  await expect(page.locator('html')).toHaveClass(/dark/);

  const views: [string, string][] = [
    [`/?p=${YEAR}`, 'home'],
    [`/explore?p=${YEAR}&node=${housekeepingId}`, 'explore'],
    [`/categories/${housekeepingId}?p=${YEAR}`, 'evolution'],
    [`/transactions?from=${YEAR}-01-01&to=${YEAR}-12-31&status=Booked`, 'transactions'],
    ['/accounts', 'accounts'],
    ['/banks', 'banks'],
    ['/rules', 'rules'],
    ['/categories', 'categories']
  ];
  for (const [address, name] of views) {
    await page.goto(address);
    await expect(page.getByRole('heading', { level: 1 }).first()).toBeVisible();
    // The charts and tables have drawn before the scan.
    await page.waitForLoadState('networkidle');
    await expectAccessible(page);
    if (name === 'home' || name === 'evolution') await shot(page, `${name}-dark`);
  }
  await context.close();
});

test('in Spanish, chosen from the browser language, the same views are accessible and use the family number format', async ({
  browser
}) => {
  // A Spanish browser, no choice made: the app detects it.
  const context = await browser.newContext({ viewport: DESKTOP, locale: 'es-ES' });
  const page = await context.newPage();
  await page.goto('/login');
  await signInThroughMock(page, 'Continuar con Google', OWNER.subject, OWNER.claims);
  await expect(page.getByRole('link', { name: 'Explorar' }).first()).toBeVisible();
  await expect(page.locator('html')).toHaveAttribute('lang', 'es');

  const views = [
    `/?p=${YEAR}`,
    `/explore?p=${YEAR}&node=${housekeepingId}`,
    `/categories/${housekeepingId}?p=${YEAR}`,
    `/transactions?from=${YEAR}-01-01&to=${YEAR}-12-31&status=Booked`,
    '/accounts',
    '/banks',
    '/rules',
    '/categories'
  ];
  for (const address of views) {
    await page.goto(address);
    await expect(page.getByRole('heading', { level: 1 }).first()).toBeVisible();
    await page.waitForLoadState('networkidle');
    await expectAccessible(page);
  }
  await context.close();
});

test('the app can be installed and never keeps a response of the API on the device', async () => {
  await desktop.goto('/');
  const manifestHref = await desktop.locator('link[rel=manifest]').getAttribute('href');
  const manifest = await (await desktop.request.get(manifestHref!)).json();
  expect(manifest.display).toBe('standalone');
  expect(manifest.id).toBe('/');
  const purposes = (manifest.icons as { purpose: string; sizes: string }[]).map((i) => `${i.sizes}:${i.purpose}`);
  expect(purposes).toEqual(expect.arrayContaining(['192x192:any', '512x512:any', '512x512:maskable']));
  await expect(desktop.locator('link[rel=apple-touch-icon]')).toHaveAttribute('href', '/apple-touch-icon.png');
  for (const icon of ['/pwa-192.png', '/pwa-512.png', '/pwa-maskable-512.png', '/apple-touch-icon.png']) {
    const response = await desktop.request.get(icon);
    expect(response.status(), icon).toBe(200);
    expect(response.headers()['content-type']).toContain('image/png');
  }

  // Wait for the service worker to take over, load the data pages once, then look in every cache: the shell is there, a response of the API never.
  await desktop.evaluate(async () => (await navigator.serviceWorker.ready).active?.state);
  await desktop.reload();
  await desktop.evaluate(async () => (await navigator.serviceWorker.ready).active?.state);
  await desktop.goto(`/?p=${YEAR}`);
  await expect(desktop.getByRole('group', { name: 'Income' })).toBeVisible();
  const cached = await desktop.evaluate(async () => {
    const urls: string[] = [];
    for (const name of await caches.keys())
      for (const request of await (await caches.open(name)).keys()) urls.push(new URL(request.url).pathname);
    return urls;
  });
  expect(cached.length).toBeGreaterThan(0);
  expect(cached.filter((u) => /^\/(api|auth|banking)(\/|$)/.test(u))).toEqual([]);
});

test('without a connection the shell opens and says so, and shows no financial data', async ({ browser }) => {
  const { context, page } = await phone(browser);
  await page.goto(`/?p=${YEAR}`);
  await page.evaluate(async () => (await navigator.serviceWorker.ready).active?.state);
  await page.reload();
  await expect(page.getByRole('group', { name: 'Income' })).toBeVisible();

  await context.setOffline(true);
  await page.reload();
  await expect(page.getByRole('heading', { name: 'You are offline' })).toBeVisible();
  await expect(page.getByText(/keeps no financial data|Nothing financial is stored/).first()).toBeVisible();
  await expectAccessible(page);
  await shot(page, 'offline-mobile');
  await context.setOffline(false);
  await context.close();
});

test('on an iPhone, which has no install prompt, the steps to add it to the Home Screen are written out', async ({
  browser
}) => {
  const { context, page } = await phone(
    browser,
    'Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Mobile/15E148 Safari/604.1'
  );
  await page.goto('/');
  await expect(page.getByText('Add Mottainai to your Home Screen').first()).toBeVisible();
  await expect(page.getByText(/Add to Home Screen/).first()).toBeVisible();
  await context.close();
});
