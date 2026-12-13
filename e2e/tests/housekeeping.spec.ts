import { expect, test, type BrowserContext, type Page } from './fixtures';
import { googleClaims, signInThroughMock } from './helpers';

// The S8 reference scenario in the browser, told after banking.spec.ts (it needs the family and the imported movements that story left): the Owner creates "Housekeeping" with "Salary" and "Taxes" below it, writes two rules,
// sees what each would do, applies them to the whole history, reads Housekeeping's total split in two, and undoes one application.
//
// The fake bank's movements have no counterparty IBAN (like many real banks), so the rules here match on the text; the IBAN condition and the hash are covered by the integration tests.
test.describe.configure({ mode: 'serial' });

const OWNER = { subject: 'google-admin-1', claims: googleClaims('admin@e2e.test', 'Admin Owner') };

interface Movement {
  amount: number;
  currency: string;
  description: string | null;
  counterpartyName: string | null;
}
interface TreeNode {
  id: string;
  path: string;
}

let context: BrowserContext;
let page: Page;
let movements: Movement[] = [];
let salaryId = '';
let taxesId = '';
let housekeepingId = '';

// What each rule should match: the same predicates as the rules, written independently over the application's own list of movements.
const salaryRule = (m: Movement) =>
  `${m.description ?? ''} ${m.counterpartyName ?? ''}`.toLowerCase().includes('mobilepay') && m.amount < 0;
const taxesRule = (m: Movement) => /comercio ficticio 0[1-3]/i.test(m.description ?? '') && m.amount < 0;
const sum = (rows: Movement[]) => Math.round(rows.reduce((total, m) => total + m.amount, 0) * 100) / 100;

/** The amount as the screens write it: the same Intl call, in the browser, so the test does not depend on the ICU data of Node. */
const money = (amount: number) =>
  page.evaluate(
    (value) =>
      new Intl.NumberFormat('es-ES', { style: 'currency', currency: 'DKK', useGrouping: 'always' }).format(value),
    amount
  );

async function loadMovements(): Promise<Movement[]> {
  const all: Movement[] = [];
  for (let n = 1; ; n++) {
    const response = await page.request.get(`/api/transactions?page=${n}&pageSize=200`);
    const body = (await response.json()) as { items: Movement[]; total: number };
    all.push(...body.items);
    if (all.length >= body.total || body.items.length === 0) return all;
  }
}

const categoryTree = async () => (await (await page.request.get('/api/categories')).json()) as TreeNode[];

async function createCategory(path: string) {
  await page.getByRole('button', { name: 'New category' }).click();
  const dialog = page.getByRole('dialog', { name: 'New category' });
  await dialog.getByLabel('Name').fill(path);
  await dialog.getByRole('button', { name: 'Save' }).click();
  await expect(dialog).toBeHidden();
}

/** A rule with a text condition on `field`, money out only, that sets `categoryId`; returns once the preview shows `matched`. */
async function writeRule(
  name: string,
  field: 'text' | 'description',
  operator: 'contains' | 'regex',
  value: string,
  categoryId: string,
  matched: number
) {
  await page.goto('/rules/new');
  await page.getByLabel('Name', { exact: true }).fill(name);
  await page.getByLabel('Field').first().selectOption(field);
  await page.getByLabel('Operator').first().selectOption(operator);
  await page.getByLabel('Text', { exact: true }).fill(value);
  await page.getByRole('button', { name: 'Add a condition' }).click();
  await page.getByLabel('Field').nth(1).selectOption('sign');
  await page.getByLabel('Direction').selectOption('debit');
  await page.getByLabel('Set the category to').selectOption(categoryId);

  // The preview follows the edits by itself; it reports without saving anything.
  await expect(page.getByText(new RegExp(`Matches ${matched} of \\d+ movements`))).toBeVisible();
}

test.beforeAll(async ({ browser }) => {
  context = await browser.newContext();
  page = await context.newPage();
});

test.afterAll(async () => {
  await context.close();
});

test('the Owner signs in and the history is there', async () => {
  await page.goto('/login');
  await signInThroughMock(page, 'Continue with Google', OWNER.subject, OWNER.claims);
  await expect(page.getByRole('link', { name: 'Categories' }).first()).toBeVisible();
  movements = await loadMovements();
  expect(movements.length).toBeGreaterThanOrEqual(55);
  // The scenario means something only if each rule has something to find.
  expect(movements.filter(salaryRule).length).toBeGreaterThan(0);
  expect(movements.filter(taxesRule).length).toBeGreaterThan(0);
});

test('Housekeeping is created with Salary and Taxes below it, by path', async () => {
  await page.getByRole('link', { name: 'Categories' }).first().click();
  await createCategory('Housekeeping/Salary');
  await createCategory('Housekeeping/Taxes');

  await expect(page.getByRole('link', { name: 'Housekeeping', exact: true })).toBeVisible();
  const tree = await categoryTree();
  housekeepingId = tree.find((n) => n.path === 'Housekeeping')!.id;
  salaryId = tree.find((n) => n.path === 'Housekeeping/Salary')!.id;
  taxesId = tree.find((n) => n.path === 'Housekeeping/Taxes')!.id;
  expect([housekeepingId, salaryId, taxesId].every(Boolean)).toBe(true);
});

test('rule 1, the salary: the preview says what it would do, and the rule is saved', async () => {
  const expected = movements.filter(salaryRule).length;
  await writeRule('Housekeeping salary', 'text', 'contains', 'MobilePay', salaryId, expected);
  await page.getByRole('button', { name: 'Save', exact: true }).click();
  await expect(page).toHaveURL(/\/rules\/[0-9a-f-]{36}$/);
});

test('rule 2, the taxes: the same, with a pattern', async () => {
  const expected = movements.filter(taxesRule).length;
  await writeRule('Housekeeping taxes', 'description', 'regex', 'COMERCIO FICTICIO 0[1-3]', taxesId, expected);
  await page.getByRole('button', { name: 'Save', exact: true }).click();
  await expect(page).toHaveURL(/\/rules\/[0-9a-f-]{36}$/);

  await page.goto('/rules');
  await expect(page.getByRole('link', { name: 'Housekeeping salary' })).toBeVisible();
  await expect(page.getByRole('link', { name: 'Housekeeping taxes' })).toBeVisible();
});

test('nothing has been classified yet: a preview and a save change no movement', async () => {
  const summary = await (
    await page.request.get(`/api/classification/summary?tree=category&nodeId=${housekeepingId}`)
  ).json();
  expect(summary.totals).toEqual([]);
});

test('each rule is applied to the whole history, after the person sees the diff', async () => {
  for (const [name, rule] of [
    ['Housekeeping salary', salaryRule],
    ['Housekeeping taxes', taxesRule]
  ] as const) {
    await page.goto('/rules');
    await page.getByRole('link', { name }).click();
    await page.getByRole('button', { name: 'Apply to history…' }).click();

    const dialog = page.getByRole('dialog', { name: 'Apply to history' });
    await expect(dialog.getByText('This is a draft: nothing has changed yet.')).toBeVisible();
    // The diff shows where the movements come from and where they go.
    await expect(dialog.getByText(/Uncategorised →/).first()).toBeVisible();
    const matching = movements.filter(rule).length;
    await expect(dialog.getByRole('button', { name: new RegExp(`^Apply ${matching} changes?$`) })).toBeVisible();
    await dialog.getByRole('button', { name: /^Apply \d+ changes?$/ }).click();
    await expect(dialog).toBeHidden();
  }
});

test('Housekeeping shows its total for the period split into Salary and Taxes, and by year', async () => {
  const salary = sum(movements.filter(salaryRule));
  const taxes = sum(movements.filter(taxesRule));
  await page.goto('/categories');
  await page.getByRole('link', { name: 'Housekeeping', exact: true }).click();
  await expect(page).toHaveURL(new RegExp(`/categories/${housekeepingId}$`));
  await expect(page.getByRole('heading', { name: 'Housekeeping', level: 1 })).toBeVisible();

  // The page is about the current month unless the address says otherwise; the fake bank's movements are all of 2021.
  await page.goto(`/categories/${housekeepingId}?p=2021&g=year`);
  const period = page.getByRole('region', { name: 'Total for the period' });
  await expect(period.locator('p').first()).toContainText(await money(salary + taxes));
  await expect(period.getByRole('row', { name: /Salary/ })).toContainText(await money(salary));
  await expect(period.getByRole('row', { name: /Taxes/ })).toContainText(await money(taxes));

  // That year's row adds up too: the evolution shows money out as a positive amount, as the chart does.
  const years = page.getByRole('region', { name: 'Evolution' });
  await expect(years.getByRole('row', { name: /^2021/ })).toContainText(await money(-(salary + taxes)));
});

test('the explorer shows the category of a movement the rule classified', async () => {
  await page.goto('/transactions?q=mobilepay');
  await expect(page.getByRole('cell', { name: 'Housekeeping/Salary' }).first()).toBeVisible();
});

test('undoing the taxes application leaves the salary where it is', async () => {
  const salary = sum(movements.filter(salaryRule));
  await page.getByRole('link', { name: 'Change history' }).first().click();
  // Newest first: the taxes application, then the salary one.
  await page.getByRole('link', { name: 'Rule applied to history' }).first().click();
  await expect(page.getByText('Applied', { exact: true }).first()).toBeVisible();
  await page.getByRole('button', { name: 'Undo' }).click();
  await expect(page.getByText('Undone', { exact: true }).first()).toBeVisible();

  await page.goto(`/categories/${housekeepingId}?p=2021`);
  const period = page.getByRole('region', { name: 'Total for the period' });
  await expect(period.locator('p').first()).toContainText(await money(salary));
  await expect(period.getByRole('row', { name: /Taxes/ })).toContainText('—');
});
