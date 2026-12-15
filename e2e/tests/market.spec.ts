import AxeBuilder from '@axe-core/playwright';
import { expect, test, type BrowserContext, type Page } from './fixtures';
import { googleClaims, signInThroughMock } from './helpers';

// INV-1 in the browser: the administrator loads the catalogue and the exchange rates from the FAKE market sources (invented instruments, no request leaves
// this machine), then a person explores the market and opens the page of each kind of asset. It needs the family auth.spec.ts leaves, and sorts before the
// dashboard spec (it must import from './fixtures' like the others: Playwright runs files with another fixture set apart, last, so the order would not hold). The numbers are the fake's: nothing here is a real price.
test.describe.configure({ mode: 'serial' });

const OWNER = { subject: 'google-admin-1', claims: googleClaims('admin@e2e.test', 'Admin Owner') };
const FAKE = 'http://127.0.0.1:5383';

interface Counts {
  all: number;
  [type: string]: number;
}
interface Run {
  kind: string;
  status: string;
}

let context: BrowserContext;
let page: Page;

test.beforeAll(async ({ browser }) => {
  context = await browser.newContext({ viewport: { width: 1280, height: 900 } });
  page = await context.newPage();
});

test.afterAll(async () => {
  await context.close();
});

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

async function fakeCalls(source: string): Promise<number> {
  const calls = (await (await context.request.get(`${FAKE}/__calls`)).json()) as Record<string, number>;
  return calls[source] ?? 0;
}

async function waitForRun(kind: string) {
  await expect
    .poll(
      async () => {
        const runs = (await (await page.request.get('/api/admin/market/runs')).json()) as Run[];
        return runs.find((run) => run.kind === kind)?.status;
      },
      { timeout: 90_000, intervals: [1_000] }
    )
    .toBe('Succeeded');
}

test('the administrator loads the catalogue and the exchange rates', async () => {
  await page.goto('/login');
  await signInThroughMock(page, 'Continue with Google', OWNER.subject, OWNER.claims);
  await expect(page.getByRole('link', { name: 'Administration' }).first()).toBeVisible();

  await page.goto('/admin?tab=market');
  await expect(page.getByText('Global reference data for the asset explorer')).toBeVisible();
  await page.getByRole('button', { name: 'Refresh catalogue' }).click();
  await expect(page.getByText('Queued.')).toBeVisible();
  await waitForRun('Catalogue');
  await page.getByRole('button', { name: 'Refresh FX rates' }).click();
  await waitForRun('Fx');
});

test('the SEC run loads official accounts, links them to a US stock and reports its coverage', async () => {
  await page.goto('/admin?tab=accounts');
  await page.getByRole('button', { name: 'Refresh SEC accounts' }).click();
  await expect(page.getByText('Queued.')).toBeVisible();
  await waitForRun('Sec');

  // The coverage the run left: one SEC company in the US, linked to the stock the fake Börse Frankfurt file lists.
  await page.reload();
  const coverage = page.getByRole('table', { name: 'Official accounts per source and home region' });
  await expect(coverage).toBeVisible();
  await expect(coverage.getByRole('row', { name: /SEC\s+US\s+1\s+1/ })).toBeVisible();
  await expectAccessible(page);

  // The stock's page reads the company's years, each saying where it comes from and when it was filed; a German stock still shows Yahoo.
  await page.goto('/market/US0000000099');
  const accounts = page.getByRole('table', { name: /^Annual accounts in/ });
  await expect(accounts).toBeVisible();
  await expect(accounts.getByText(/^SEC 10-K · filed /).first()).toBeVisible();
  await expect(accounts.getByRole('rowheader')).toHaveCount(5);
  await expect(page.getByText(/Source for personal use/)).toHaveCount(0);
});

test('the ESEF run loads European official accounts, ties them to a stock by its issuer code and shows the country coverage', async () => {
  await page.goto('/admin?tab=accounts');
  // A person sets the issuer code of a stock (the import of GLEIF does it in production); the run ties the stock to the register's company by it.
  await page.getByLabel('Asset key (an ISIN)').fill('XX0000000003');
  await page.getByLabel('Issuer code (LEI)').fill('AAAAAAAAAAAAAAAAAA42');
  await page.getByRole('button', { name: 'Set issuer' }).first().click();
  await expect(page.getByText('Saved.')).toBeVisible();

  await page.getByRole('button', { name: 'Refresh ESEF accounts' }).click();
  await waitForRun('Esef');

  await page.reload();
  const coverage = page.getByRole('table', { name: 'Official accounts per source and home region' });
  await expect(coverage.getByRole('row', { name: /ESEF\s+Europe\s+1\s+1/ })).toBeVisible();
  await expect(page.getByText(/ESEF: index read through/)).toBeVisible();
  await expectAccessible(page);

  // The stock reads the company's three fiscal years, each saying the register published it, in euros; the SEC's US stock above still shows the SEC.
  await page.goto('/market/XX0000000003');
  const accounts = page.getByRole('table', { name: /^Annual accounts in/ });
  await expect(accounts).toBeVisible();
  // Three official years, plus the stock's older Yahoo-only year that the register does not cover.
  await expect(accounts.getByRole('rowheader')).toHaveCount(4);
  await expect(accounts.getByText(/^ESEF · published /)).toHaveCount(3);
  // The older year is Yahoo's, so the page still says that source is for personal use.
  await expect(page.getByText(/Source for personal use/)).toHaveCount(1);
});

test('the explorer counts add up, in every type and in the total', async () => {
  const yahooBefore = await fakeCalls('yahoo');
  await page.goto('/market');
  const chips = page.getByRole('group', { name: 'Asset type' });
  await expect(chips.getByRole('button', { name: /^All/ })).toBeVisible();

  const body = (await (await page.request.get('/api/market/instruments?size=1')).json()) as { counts: Counts };
  const { all, ...types } = body.counts;
  expect(all).toBeGreaterThan(20);
  expect(Object.values(types).reduce((a, b) => a + b, 0)).toBe(all);
  // Ten Xetra instruments (five stocks, ...), two stocks only Frankfurt lists (a Tokyo share and a US one, INV-5), plus the curated seed: crypto, indices, commodities and the cash account.
  expect(types.stock).toBe(7);
  expect(types.etp).toBe(5);
  expect(types.crypto).toBe(8);
  expect(types.cash).toBe(1);
  await expect(page.getByText(new RegExp(`^${all} assets`))).toBeVisible();

  // Browsing never asks a price source: prices are fetched when somebody opens an asset.
  expect(await fakeCalls('yahoo')).toBe(yahooBefore);
  await expectAccessible(page);
});

test('search finds by name, by ticker and by ISIN, and the type lives in the address', async () => {
  const search = page.getByRole('searchbox');
  for (const term of ['alfa', 'ALF', 'XX0000000001']) {
    await search.fill(term);
    await expect(page.getByRole('link', { name: /ALFA ENERGIA/i })).toBeVisible();
    await expect(page).toHaveURL(/q=/);
  }
  // A share only Börse Frankfurt lists (a Tokyo company) is in the catalogue too; the bond in the same file is not.
  await search.fill('zeta');
  await expect(page.getByRole('link', { name: /ZETA TOBACO TOKYO/i })).toBeVisible();
  await expect(page.getByRole('link', { name: /BOND/i })).toHaveCount(0);
  await search.fill('zzzzzz');
  await expect(page.getByText(/No results for "zzzzzz"/)).toBeVisible();

  await search.fill('');
  await page.getByRole('button', { name: /^Crypto/ }).click();
  await expect(page).toHaveURL(/type=crypto/);
  await expect(page.getByRole('link', { name: /Bitcoin/ })).toBeVisible();
  await expect(page.getByRole('link', { name: /ALFA ENERGIA/i })).toHaveCount(0);

  // The view "by type" shows each type with its own heading.
  await page.goto('/market?view=type');
  for (const heading of ['Stocks', 'ETFs', 'Crypto', 'Indices', 'Commodities', 'Interest account']) {
    await expect(page.getByRole('heading', { name: new RegExp(`^${heading} \\d+$`) })).toBeVisible();
  }
});

test('a stock page shows every block, with its sources, and answers the toggles', async () => {
  await page.goto('/market?q=XX0000000001');
  await page.getByRole('link', { name: /ALFA ENERGIA/i }).click();
  await expect(page).toHaveURL(/\/market\/XX0000000001$/);
  await expect(page.getByRole('heading', { level: 1, name: /ALFA ENERGIA/i })).toBeVisible();

  for (const title of [
    'Price history',
    'Quote',
    'Return and risk',
    'How much would you have today?',
    'Dividends',
    'Key data',
    'Annual accounts',
    'About the asset',
    'Catalogue data'
  ]) {
    await expect(page.getByRole('heading', { name: title })).toBeVisible();
  }
  await expect(page.getByText(/Yahoo Finance · upd\./).first()).toBeVisible();

  // INV-4: the annual accounts were fetched on demand, four years of them, with the figures the source did not give saying "No data" and the personal-use note.
  const accounts = page.getByRole('table', { name: 'Annual accounts in EUR' });
  await expect(accounts.getByRole('rowheader')).toHaveText(['2022', '2023', '2024', '2025']);
  await expect(accounts.getByText('No data').first()).toBeVisible();
  await expect(page.getByText(/Source for personal use/)).toBeVisible();
  // The sector comes from the taxonomy, with who classified it.
  await expect(page.getByText('Sector set by Yahoo Finance')).toBeVisible();
  await expect(page.getByRole('link', { name: /Open in Trade Republic/ })).toHaveAttribute('target', '_blank');
  await expect(page.getByText('Annual dividend')).toBeVisible();
  await expect(page.getByText('Annualised return')).toBeVisible();
  // The about text carries its Wikipedia attribution and licence.
  await expect(page.getByRole('link', { name: /on Wikipedia/ })).toHaveAttribute(
    'href',
    /^https:\/\/es\.wikipedia\.org\//
  );
  await expect(page.getByText(/available under the/)).toBeVisible();
  await expect(page.getByText(/General information, not financial advice/)).toBeVisible();

  // Ranges and the footer of the chart.
  await page.getByRole('group', { name: 'Period' }).getByRole('button', { name: '1M' }).click();
  await expect(page.getByText(/\d+ points · EUR/)).toBeVisible();
  await page.getByRole('group', { name: 'Period' }).getByRole('button', { name: '5Y' }).click();
  await expect(page.getByText(/\d+ points · EUR/)).toBeVisible();

  // The dollar toggle converts day by day with the ECB rates and says what the source quoted.
  await page.getByRole('group', { name: 'Currency' }).getByRole('button', { name: '$' }).click();
  await expect(page.getByText(/converted from EUR with the daily ECB rates/)).toBeVisible();
  await expect(page.getByRole('table', { name: 'Annual accounts in USD' })).toBeVisible();
  await expect(page.getByText(/Converted from EUR to USD at the ECB rate of each year-end/)).toBeVisible();
  await page.getByRole('group', { name: 'Currency' }).getByRole('button', { name: '€' }).click();

  // The simulator: five years back from now, sixty contributions.
  await expect(page.getByText(/60 monthly contributions/)).toBeVisible();
  await expect(page.getByText('You would have contributed')).toBeVisible();
  await expectAccessible(page);
  await page.screenshot({ path: 'screenshots/market-stock.png', fullPage: true });
});

test('the explorer names a classified stock by its sector, in the language of the page', async () => {
  await page.goto('/market?q=XX0000000001');
  const card = page.getByRole('link', { name: /ALFA ENERGIA/i });
  await expect(card.getByText('Machinery')).toBeVisible();
  await page.evaluate(() => localStorage.setItem('mottainai.lang', 'es'));
  await page.reload();
  await expect(page.getByRole('link', { name: /ALFA ENERGIA/i }).getByText('Maquinaria')).toBeVisible();
  await page.evaluate(() => localStorage.removeItem('mottainai.lang'));
});

test('a stock Yahoo has no accounts for says so, with the reason, and does not break the page', async () => {
  await page.goto('/market/XX0000000010');
  await expect(page.getByRole('heading', { name: 'Annual accounts' })).toBeVisible();
  await expect(page.getByText('No data: the annual accounts of this company are not stored yet.')).toBeVisible();
  await expect(page.getByText(/We could not update the annual accounts/)).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Price history' })).toBeVisible();
});

test('an accumulating fund says so, and a crypto page has no dividends or catalogue sector', async () => {
  await page.goto('/market/XX0000000006');
  await expect(page.getByRole('heading', { name: 'Dividends' })).toBeVisible();
  await expect(page.getByText(/Accumulating fund/)).toBeVisible();

  await page.goto('/market/bitcoin');
  await expect(page.getByRole('heading', { level: 1, name: 'Bitcoin' })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Price history' })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Dividends' })).toHaveCount(0);
});

test('an index cannot be bought, an ETC is marked, and the cash account has no price blocks', async () => {
  await page.goto('/market/dax');
  await expect(page.getByRole('heading', { level: 1, name: /DAX/ })).toBeVisible();
  await expect(page.getByText(/An index cannot be bought directly/)).toBeVisible();
  await expect(page.getByRole('link', { name: /Open in Trade Republic/ })).toHaveCount(0);

  await page.goto('/market?q=oro');
  await expect(page.getByText('ETC', { exact: true })).toBeVisible();

  await page.goto('/market/cuenta-remunerada');
  await expect(page.getByRole('heading', { level: 1, name: 'Cuenta remunerada' })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'About the asset' })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Quote' })).toHaveCount(0);
  await expect(page.getByRole('heading', { name: 'Price history' })).toHaveCount(0);
  await expect(page.getByRole('group', { name: 'Currency' })).toHaveCount(0);
});

// The toggle of the checks block (the chart's own "Show table" must not match).
const SHOW_FOLDED = /^Show \d+ (fine|without data|do(es)? not apply)/;
const MOSTRAR_FOLDED = /^Mostrar \d+ (bien|sin datos|no aplican?)/;

test('a stock page opens with the checks: five questions, no verdict, and a missing figure says why', async () => {
  await page.goto('/market/XX0000000001');
  const checks = page.getByRole('heading', { name: 'Checks', exact: true });
  await expect(checks).toBeVisible();
  // The price history opens the page and the simulator follows; the checks come right after them (a side column on a wide screen).
  const order = await page.evaluate(() => {
    const titles = [...document.querySelectorAll('h2')].map((h) => h.textContent);
    return [
      titles.indexOf('Price history'),
      titles.indexOf('How much would you have today?'),
      titles.indexOf('Checks')
    ];
  });
  expect(order[0]).toBeGreaterThanOrEqual(0);
  expect(order[0]).toBeLessThan(order[1]);
  expect(order[1]).toBeLessThan(order[2]);
  // The key figures stay in a bar of their own, with the counts only.
  const bar = page.getByRole('region', { name: 'Key figures' });
  await expect(bar).toBeVisible();
  await expect(bar.getByRole('img', { name: /alerts?, \d+ warnings?, \d+ fine/ })).toBeVisible();

  for (const question of [
    'Is it expensive?',
    'Is it a good business?',
    'Is it growing?',
    'Can it handle its debt?',
    'Is it risky?',
    'Is the data reliable?'
  ]) {
    await expect(page.getByRole('heading', { name: question })).toBeVisible();
  }
  // Only counts, never a grade; the weekly screen has not run, so the price against the valuation range is "No data" with that reason.
  await expect(page.getByTestId('checks-summary')).toHaveText(/^\d+ alerts? · \d+ warnings? · \d+ fine/);
  // Fine and no-data lines are folded away until asked for.
  await expect(page.locator('[data-check="price-vs-range"]')).toHaveCount(0);
  await page.getByRole('button', { name: SHOW_FOLDED }).click();
  await expect(page.locator('[data-check="price-vs-range"]')).toHaveAttribute('data-level', 'NoData');
  await expect(page.locator('[data-check="price-vs-range"]')).toContainText(
    'No data: the weekly screen has not evaluated this stock.'
  );
  await expect(page.getByRole('heading', { name: 'Before you place an order' })).toBeVisible();
  await expect(page.getByText('General information, not advice.')).toBeVisible();
  await expect(page.getByText('Past returns do not guarantee future ones.')).toBeVisible();

  await page.locator('[data-check="net-debt-ebitda"]').getByText('Why does it matter?').click();
  await expect(page.getByText(/Net debt over EBITDA is how many years/)).toBeVisible();
  await expectAccessible(page);

  // The long-term checklist: the five key indicators, the nine criteria of the initial screen counted apart, and the thirteen questions.
  await page.getByRole('tab', { name: 'Long-term checklist' }).click();
  await expect(page.getByTestId('checklist')).toBeVisible();
  await expect(page.locator('[data-indicator]')).toHaveCount(5);
  await expect(page.locator('[data-screen]')).toHaveCount(9);
  await expect(page.getByTestId('screen-summary')).toHaveText(/^Meets \d+ of 9/);
  await expect(page.locator('[data-item]')).toHaveCount(13);
  // A question opens on its own, and the ones only a person can answer say so and store nothing.
  await page.locator('[data-item="business-model"] summary').click();
  await expect(
    page.locator('[data-item="business-model"]').getByText('This one is for you to answer: nothing is stored about it.')
  ).toBeVisible();
  await expectAccessible(page);
});

test('a stock of a region the funnel does not rank says so, and the checks follow the language switch', async () => {
  await page.goto('/market/XX0000000011');
  await page.getByRole('button', { name: SHOW_FOLDED }).click();
  await expect(page.locator('[data-check="price-vs-range"]')).toContainText(
    'No data: this region does not enter the weekly screen yet.'
  );
  await expect(page.getByText(/5–10 % of a portfolio/)).toBeVisible();

  await page.evaluate(() => localStorage.setItem('mottainai.lang', 'es'));
  await page.reload();
  await expect(page.getByRole('heading', { name: 'Comprobaciones', exact: true })).toBeVisible();
  await expect(page.getByRole('heading', { name: '¿Está cara?' })).toBeVisible();
  await page.getByRole('button', { name: MOSTRAR_FOLDED }).click();
  await expect(page.locator('[data-check="price-vs-range"]')).toContainText(
    'Sin datos: esta región aún no entra en el embudo.'
  );
  await expect(page.getByRole('heading', { name: 'Antes de dar la orden' })).toBeVisible();
  await expect(page.getByText('Información general, no asesoramiento.')).toBeVisible();
  await page.evaluate(() => localStorage.removeItem('mottainai.lang'));
});

test('a bank gets "does not apply" on debt, cash flow and margins, and the administrator runs the checks', async () => {
  // The page loads the bank's accounts and its Yahoo classification on demand; the checks run afterwards read them.
  await page.goto('/market/XX0000000004');
  await expect(page.getByRole('heading', { name: 'Annual accounts' })).toBeVisible();
  await expect(page.getByText('Sector set by Yahoo Finance')).toBeVisible();

  const done = async () => {
    const runs = (await (await page.request.get('/api/admin/market/runs')).json()) as Run[];
    return runs.filter((run) => run.kind === 'Checks' && run.status === 'Succeeded').length;
  };
  const before = await done();
  await page.goto('/admin?tab=funnel');
  await page.getByRole('button', { name: 'Run the checks' }).click();
  await expect(page.getByText('Queued.')).toBeVisible();
  await expect.poll(done, { timeout: 90_000, intervals: [1_000] }).toBeGreaterThan(before);

  await page.reload();
  await expect(page.getByRole('heading', { name: 'Checks', exact: true })).toBeVisible();
  await expect(page.getByText(/Thresholds version \d+/)).toBeVisible();
  await expect(page.getByRole('table', { name: 'Number of stocks at each level, per check' })).toBeVisible();
  await expectAccessible(page);

  await page.goto('/market/XX0000000004');
  await page.getByRole('button', { name: SHOW_FOLDED }).click();
  for (const key of [
    'net-debt-ebitda',
    'fcf-years',
    'payout',
    'margin-trend',
    'roic',
    'roic-years',
    'net-margin',
    'interest-coverage'
  ]) {
    await expect(page.locator(`[data-check="${key}"]`)).toHaveAttribute('data-level', 'NotApplicable');
  }
  await expect(page.locator('[data-check="net-debt-ebitda"]')).toContainText('Does not apply to banks and insurers');
});

test('an unknown asset and a malformed address are a not-found page', async () => {
  await page.goto('/market/XX0000000099');
  await expect(page.getByRole('heading', { name: 'Page not found' })).toBeVisible();
  await page.goto('/market/..%2Fadmin');
  await expect(page.getByRole('heading', { name: 'Page not found' })).toBeVisible();
});

test('the service worker still caches no market data', async () => {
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

test('the market pages follow the language switch', async () => {
  await page.goto('/market');
  await page.evaluate(() => localStorage.setItem('mottainai.lang', 'es'));
  await page.reload();
  await expect(page.getByRole('heading', { level: 1, name: 'Explora el mercado' })).toBeVisible();
  await expect(page.getByRole('group', { name: 'Tipo de activo' })).toBeVisible();
  await expectAccessible(page);

  await page.goto('/market/XX0000000001');
  await expect(page.getByRole('heading', { name: 'Evolución del precio' })).toBeVisible();
  await expect(page.getByRole('heading', { name: '¿Cuánto tendrías hoy?' })).toBeVisible();
  await expect(page.getByText(/Yahoo Finance · act\./).first()).toBeVisible();
  await expect(page.getByRole('link', { name: /Abrir en Trade Republic/ })).toBeVisible();
  await expectAccessible(page);
  await page.evaluate(() => localStorage.removeItem('mottainai.lang'));
});
