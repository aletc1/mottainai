import { fileURLToPath } from 'node:url';
import pg from 'pg';
import { expect, test } from './fixtures';
import { googleClaims, signInThroughMock } from './helpers';

// An imported credit card (docs/credit-cards.md): the Owner adds one billed to the account banking.spec connected, previews an invented CaixaBank statement, imports it, imports it again and deletes
// the card. It sorts last: it changes that account's currency, which the fake bank gives as DKK and the statements are in euros.
test.describe.configure({ mode: 'serial' });

const OWNER = { subject: 'google-admin-1', claims: googleClaims('admin@e2e.test', 'Admin Owner') };
const STATEMENT = fileURLToPath(new URL('../../tests/fixtures/cards/caixa-card.xls', import.meta.url));

test.beforeAll(async () => {
  const db = new pg.Client({
    host: 'localhost',
    port: 55433,
    user: 'postgres',
    password: 'e2e-only-throwaway',
    database: 'mottainai'
  });
  await db.connect();
  try {
    await db.query("update bank_accounts set currency = 'EUR' where bank_connection_id is not null");
  } finally {
    await db.end();
  }
});

test('a card statement is previewed, imported once and not twice, and the card is deleted', async ({ page }) => {
  await page.goto('/login');
  await signInThroughMock(page, 'Continue with Google', OWNER.subject, OWNER.claims);
  await page.goto('/accounts');

  await page.getByRole('button', { name: 'Add a credit card' }).click();
  await page.getByLabel('Account that pays the bill').selectOption({ index: 1 });
  await page.getByLabel('Card name').fill('Invented card');
  await page.getByLabel('Text of the bill in the account').fill('MASTERCARD');
  await page.getByRole('button', { name: 'Create card' }).click();
  await expect(page.getByRole('heading', { name: 'Invented card' })).toBeVisible();

  await page.getByLabel('Statement file').setInputFiles(STATEMENT);
  await page.getByRole('button', { name: 'Preview', exact: true }).click();
  await expect(page.getByText('4 new · 0 already imported · 0 before the start date')).toBeVisible();
  await page.getByRole('button', { name: 'Import', exact: true }).click();
  await expect(page.getByText('4 movements imported.')).toBeVisible();

  await page.getByRole('button', { name: 'Preview', exact: true }).click();
  await expect(page.getByText('0 new · 4 already imported · 0 before the start date')).toBeVisible();

  await page.getByRole('button', { name: 'Delete card' }).click();
  await page.getByRole('button', { name: 'Delete the card and its movements' }).click();
  await expect(page).toHaveURL(/\/accounts$/);
  await expect(page.getByText('Invented card')).toHaveCount(0);
});
