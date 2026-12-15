import AxeBuilder from '@axe-core/playwright';
import { expect, test, type BrowserContext, type Page } from './fixtures';
import { cleanUp, seedFunnel, type Seeded } from './funnel-seed';
import { googleClaims, signInThroughMock } from './helpers';

// INV-8 in the browser: the "En el foco" page, the funnel block of a stock and the explorer's filters, over two weekly runs written straight into the database (tests/funnel-seed.ts): the real engine needs
// a universe the fake sources do not have, and the page shows the stored snapshot. The file name sorts after market.spec.ts (which expects the funnel not to have run) and before the specs that follow, and
// the seed is taken away at the end. It needs the family auth.spec.ts leaves.
test.describe.configure({ mode: 'serial' });

const OWNER = { subject: 'google-admin-1', claims: googleClaims('admin@e2e.test', 'Admin Owner') };

let context: BrowserContext;
let page: Page;
let seeded: Seeded;

test.beforeAll(async ({ browser }) => {
  await cleanUp(); // what an interrupted earlier run may have left
  seeded = await seedFunnel();
  context = await browser.newContext({ viewport: { width: 1280, height: 900 } });
  page = await context.newPage();
});

test.afterAll(async () => {
  await context.close();
  await cleanUp();
});

async function expectAccessible(target: Page, include?: string) {
  let builder = new AxeBuilder({ page: target }).withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa']);
  if (include) builder = builder.include(include);
  const results = await builder.analyze();
  const bad = results.violations.filter((v) => v.impact === 'serious' || v.impact === 'critical');
  expect(
    bad.map((v) => `${v.id} (${v.impact}): ${v.nodes.map((n) => n.target.join(' ')).join(' | ')}`),
    'accessibility violations'
  ).toEqual([]);
}

const table = (target: Page) => target.getByTestId('focus-table');
const row = (target: Page, key: string) => table(target).locator(`[data-key="${key}"]`);

test('the administrator signs in and the market area has its two sections', async () => {
  await page.goto('/login');
  await signInThroughMock(page, 'Continue with Google', OWNER.subject, OWNER.claims);
  await expect(page.getByRole('link', { name: 'Administration' }).first()).toBeVisible();

  await page.goto('/market');
  const tabs = page.getByRole('navigation', { name: 'Market sections' });
  await tabs.getByRole('link', { name: 'In focus' }).click();
  await expect(page).toHaveURL(/\/market\/focus$/);
  await expect(page.getByRole('heading', { level: 1, name: 'In focus' })).toBeVisible();
});

test('the global list of the latest Monday shows rank, movement, checks, range and the week’s data', async () => {
  await page.goto('/market/focus');
  await expect(table(page)).toBeVisible();
  await expect(page.getByText('Screen of 14/12/2026', { exact: true })).toBeVisible();
  await expect(page.getByText('parameters v1', { exact: true })).toBeVisible();
  await expect(page.getByTestId('focus-data-dates')).toContainText('Europe: accounts read 8/12/2026–13/12/2026');
  await expect(page.getByText(/5–10 % of a portfolio/)).toBeVisible();

  const keys = await table(page)
    .locator('tbody tr')
    .evaluateAll((rows) => rows.map((r) => r.getAttribute('data-key')));
  expect(keys).toEqual(['foco-02', 'foco-01', 'foco-04', 'foco-09', 'foco-05', 'foco-06', 'foco-07', 'foco-08']);

  await expect(row(page, 'foco-02')).toContainText('Up 1 place');
  await expect(row(page, 'foco-01')).toContainText('Down 1 place');
  await expect(row(page, 'foco-09')).toContainText('New');
  await expect(row(page, 'foco-02').getByRole('img', { name: '1 alert, 0 warnings, 1 fine' })).toBeVisible();
  await expect(row(page, 'foco-01').getByRole('img', { name: '0 alerts, 1 warning, 2 fine' })).toBeVisible();

  // The price against the range, in words for a screen reader and never in colour.
  await expect(
    row(page, 'foco-04').getByRole('img', { name: /The price is above the highest value of the range/ })
  ).toBeVisible();
  await expect(
    row(page, 'foco-06').getByRole('img', { name: /The price is below the lowest value of the range/ })
  ).toBeVisible();
  await expect(row(page, 'foco-01').getByRole('img', { name: /The price is inside the range/ })).toBeVisible();
  await expect(row(page, 'foco-07')).toContainText('No range');
  await expect(row(page, 'foco-01')).toContainText(/\d+ weeks? in a row/);

  for (const note of [
    'General information, not advice.',
    'A list calculated with fixed rules, the same for everyone, not a recommendation.',
    'Past returns do not guarantee future ones.'
  ]) {
    await expect(page.getByTestId('focus-notes').getByText(note)).toBeVisible();
  }
  await expectAccessible(page);
});

test('the movements of the week say who entered, who left and why in plain words', async () => {
  await page.goto('/market/focus');
  await expect(page.getByTestId('movements-exited')).toContainText(
    'Gamma Software left (was 3): it no longer meets: its net debt is more than 3 times its EBITDA'
  );
  await expect(page.getByTestId('movements-entered')).toContainText('Iota Bio entered at place 4');
  await expect(page.getByTestId('movements-moved')).toContainText('Delta Industria moved from place 4 to place 3');
  await expect(page.getByText('Compared with the screen of 7/12/2026.')).toBeVisible();
});

test('a region and a sector narrow the list, numbered again, and the address keeps them', async () => {
  await page.goto('/market/focus');
  await expect(table(page)).toBeVisible();
  await page.getByLabel('Region').selectOption('Europe');
  await expect(page).toHaveURL(/scope=region%3AEurope/);
  await expect.poll(() => table(page).locator('tbody tr').count()).toBe(4);
  await expect(row(page, 'foco-01')).toContainText('Global #2');
  await expect(row(page, 'foco-01')).toContainText('in the list of Europe');
  await expect(page.getByRole('heading', { level: 2, name: 'Europe' })).toBeVisible();

  await page.getByLabel('Sector').selectOption('health');
  await expect(page).toHaveURL(/scope=region%3AEurope%2Csector%3Ahealth/);
  await expect.poll(() => table(page).locator('tbody tr').count()).toBe(3);

  // A link keeps the whole view: the other member of the family opens the same list.
  const link = page.url();
  await page.goto('about:blank');
  await page.goto(link);
  await expect(page.getByLabel('Region')).toHaveValue('Europe');
  await expect(page.getByLabel('Sector')).toHaveValue('health');
  await expect.poll(() => table(page).locator('tbody tr').count()).toBe(3);

  // The movements of a scope that is not stored are worked out from the two runs.
  await expect(page.getByTestId('movements-entered')).toContainText('Iota Bio');
  await expect(page.getByText('Worked out from the two screens.')).toBeVisible();
});

test('a region the funnel does not rank says so instead of an empty table, and an invalid list is refused', async () => {
  await page.goto('/market/focus?scope=region:Japan');
  await expect(page.getByTestId('focus-unranked')).toContainText('This region does not enter the funnel yet.');
  await expect(table(page)).toHaveCount(0);

  await page.goto('/market/focus?scope=region:Mars');
  await expect(page.getByText(/That list does not exist/)).toBeVisible();
  await page.goto('/market/focus?run=nonsense');
  await expect(page.getByText('That week does not exist. Choose one from the list.')).toBeVisible();
});

test('the week switcher goes back to the first run and forward again, and the run is in the address', async () => {
  await page.goto('/market/focus');
  await expect(page.getByRole('button', { name: 'Next week' })).toBeDisabled();
  await page.getByRole('button', { name: 'Previous week' }).click();
  await expect(page).toHaveURL(new RegExp(`run=${seeded.runOne}`));
  await expect(page.getByText('Screen of 7/12/2026', { exact: true })).toBeVisible();
  await expect(row(page, 'foco-01')).toContainText('1');
  const keys = await table(page)
    .locator('tbody tr')
    .evaluateAll((rows) => rows.map((r) => r.getAttribute('data-key')));
  expect(keys).toEqual(['foco-01', 'foco-02', 'foco-03', 'foco-04', 'foco-05', 'foco-06', 'foco-07', 'foco-08']);
  await expect(page.getByText('This is the first screen, so every company in the list is new.')).toBeVisible();

  await page.getByLabel('Choose a week').selectOption(seeded.runTwo);
  await expect(page).not.toHaveURL(/run=/);
  await expect(page.getByText('Screen of 14/12/2026', { exact: true })).toBeVisible();
});

test('the filters hide companies with alerts, say how many, and keep the ranks', async () => {
  await page.goto('/market/focus');
  await expect(table(page)).toBeVisible();

  await page.getByRole('button', { name: 'No debt alerts' }).click();
  await expect(page.getByTestId('focus-hidden')).toContainText('1 hidden by the filter');
  await expect(row(page, 'foco-02')).toHaveCount(0);
  await expect.poll(() => table(page).locator('tbody tr').count()).toBe(7);

  await page.getByRole('button', { name: 'No alerts ⛔' }).click();
  await expect(page.getByTestId('focus-hidden')).toContainText('2 hidden by the filter');
  await expect(row(page, 'foco-04')).toHaveCount(0);
  // The company that was third is still second in the list it appears in: the ranks do not close up.
  await expect(row(page, 'foco-01')).toContainText('2');
  await expect(page).toHaveURL(/noAlerts=1/);
  await expect(page).toHaveURL(/noDebtAlerts=1/);
});

test('a row opens the asset page, whose funnel block explains where the stock stands and why', async () => {
  await page.goto('/market/focus');
  await row(page, 'foco-01').getByRole('link', { name: 'Open Alfa Salud' }).click();
  await expect(page).toHaveURL(/\/market\/foco-01$/);

  const block = page.locator('#block-funnel');
  await expect(block.getByRole('heading', { name: 'Funnel and fundamentals' })).toBeVisible();
  await expect(block).toContainText('Place 2 of 8 in the global ranking');
  await expect(block).toContainText(/in the global focus list since 7\/12\/2026 \(2 weeks in a row\)/);
  await expect(block).toContainText('Earns more from its assets than 89 % of its sector.');
  await expect(block.getByRole('table', { name: /Ratios used by the screen/ })).toContainText(
    '2025 · EUR · Yahoo Finance'
  );
  await expect(block.getByRole('img', { name: /valuation range from/ })).toBeVisible();
  await expect(block).toContainText('A range calculated with fixed rules, not a target price.');
  await expect(block).toContainText('Ranked in 2 of the latest screens, between place 1 and place 2.');
  await expect(block).toContainText('weekly screen of 14/12/2026 · parameters v1');
  const order = await page.evaluate(() => [...document.querySelectorAll('h2')].map((h) => h.textContent));
  // The price history and the simulator open the page; the checks and the funnel follow them (a side column on a wide screen).
  expect(order.indexOf('Price history')).toBeLessThan(order.indexOf('How much would you have today?'));
  expect(order.indexOf('How much would you have today?')).toBeLessThan(order.indexOf('Checks'));
  expect(order.indexOf('Checks')).toBeLessThan(order.indexOf('Funnel and fundamentals'));
  await expectAccessible(page, '#block-funnel');
});

test('a stock that left the ranking says which rule stopped it, and a region that is not ranked says so', async () => {
  await page.goto('/market/foco-03');
  const block = page.locator('#block-funnel');
  await expect(block).toContainText(
    'Not in the ranking: it does not meet: its net debt is more than 3 times its EBITDA'
  );
  await expect(block).toContainText('It stopped at the step “Filters”.');

  await page.goto('/market/foco-jp');
  await expect(page.locator('#block-funnel')).toContainText('This region does not enter the funnel yet.');
});

test('the explorer filters by focus, region, sector and alerts before the counts, and its cards say the place in focus', async () => {
  await page.goto('/market');
  const types = page.getByRole('group', { name: 'Asset type' });
  await expect(types.getByRole('button', { name: /^All/ })).toBeVisible();

  await page.getByRole('button', { name: 'In focus this week' }).first().click();
  await expect(page).toHaveURL(/inFocus=1/);
  await expect(types.getByRole('button', { name: /^Stocks/ })).toContainText('8');
  await expect(types.getByRole('button', { name: /^All/ })).toContainText('8');
  await expect(types.getByRole('button', { name: /^ETFs/ })).toContainText('0'); // the other types drop out and the chips still add up
  await expect(page.getByRole('link', { name: /Beta Energía/ })).toContainText('In focus · #1');
  await expect(
    page.getByRole('link', { name: /Beta Energía/ }).getByRole('img', { name: '1 alert, 0 warnings, 1 fine' })
  ).toBeVisible();

  await page.getByLabel('Region').first().selectOption('Europe');
  await expect(types.getByRole('button', { name: /^All/ })).toContainText('4');
  await page.getByLabel('Sector').first().selectOption('health');
  await expect(types.getByRole('button', { name: /^All/ })).toContainText('3');
  await expect(page).toHaveURL(/region=Europe/);
  await expect(page).toHaveURL(/sector=health/);

  await page.goto('/market?inFocus=1&noAlerts=1');
  await expect(types.getByRole('button', { name: /^All/ })).toContainText('6');
  await expectAccessible(page);
});

test('the pages work on a phone: cards instead of a table, and the explorer’s filters in a sheet', async ({
  browser
}) => {
  const phone = await browser.newContext({
    viewport: { width: 390, height: 844 },
    storageState: await context.storageState()
  });
  const mobile = await phone.newPage();
  await mobile.goto('/market/focus');
  await expect(mobile.getByTestId('focus-cards')).toBeVisible();
  await expect(mobile.getByTestId('focus-table')).toBeHidden();
  await expect(mobile.getByTestId('focus-cards').locator('li')).toHaveCount(8);
  await expect(mobile.getByTestId('focus-cards').locator('[data-key="foco-02"]')).toContainText('Beta Energía');
  await expectAccessible(mobile);

  await mobile.goto('/market?region=Europe');
  await expect(mobile.getByRole('button', { name: 'Filters (1)' })).toBeVisible();
  await mobile.getByRole('button', { name: 'Filters (1)' }).click();
  const sheet = mobile.getByRole('dialog', { name: 'Filter the explorer' });
  await sheet.getByRole('button', { name: 'In focus this week' }).click();
  await expect(mobile).toHaveURL(/inFocus=1/);
  await sheet.getByRole('button', { name: 'Clear filters' }).click();
  await expect(mobile).not.toHaveURL(/inFocus=|region=/);
  await phone.close();
});

test('offline, the page shows the last list it loaded with its date, and nothing of /api is cached', async () => {
  await page.goto('/market/focus');
  await expect(table(page)).toBeVisible();
  await expect.poll(() => page.evaluate(() => localStorage.getItem('mottainai.market.focus.last') !== null)).toBe(true);

  await context.setOffline(true);
  await page.getByLabel('Region').selectOption('US'); // a list that is not in memory: there is nothing to fetch it with
  await expect(page.getByText(/You are offline\. This is the last list you loaded, on/)).toBeVisible();
  await expect(table(page).locator('tbody tr')).toHaveCount(8);

  // Reopened with no connection at all, the app cannot ask who is signed in: the offline page still shows the last public list, with its date.
  await page.reload();
  await expect(page.getByRole('heading', { name: 'You are offline' })).toBeVisible();
  await expect(page.getByText(/You are offline\. This is the last list you loaded, on/)).toBeVisible();
  await expect(table(page).locator('tbody tr')).toHaveCount(8);
  await context.setOffline(false);

  const cached = await page.evaluate(async () => {
    const urls: string[] = [];
    for (const name of await caches.keys()) {
      for (const request of await (await caches.open(name)).keys()) urls.push(new URL(request.url).pathname);
    }
    return urls;
  });
  expect(
    cached.filter((path) => path.startsWith('/api') || path.startsWith('/auth') || path.startsWith('/banking'))
  ).toEqual([]);
});

test('the page follows the language switch, reasons included', async () => {
  await page.goto('/market/focus');
  await page.evaluate(() => localStorage.setItem('mottainai.lang', 'es'));
  await page.reload();
  await expect(page.getByRole('heading', { level: 1, name: 'En el foco' })).toBeVisible();
  await expect(page.getByText('Embudo del 14/12/2026', { exact: true })).toBeVisible();
  await expect(page.getByTestId('movements-exited')).toContainText(
    'ya no cumple: su deuda neta es superior a 3 veces su EBITDA'
  );
  await expect(page.getByTestId('focus-notes')).toContainText(
    'Una lista calculada con reglas fijas e iguales para todos, no una recomendación.'
  );
  await expectAccessible(page);

  await page.goto('/market/foco-01');
  await expect(page.locator('#block-funnel').getByRole('heading', { name: 'Embudo y fundamentales' })).toBeVisible();
  await expect(page.locator('#block-funnel')).toContainText('Puesto 2 de 8 en el ranking global');
  await page.evaluate(() => localStorage.removeItem('mottainai.lang'));
});
