import { expect, test } from '@playwright/test';

// The privacy notice and the terms are public: a bank-connection provider asks for their URLs before it registers the application.
test.describe('legal pages', () => {
  test('are readable without signing in, in English and in Spanish', async ({ page }) => {
    await page.goto('/privacy');
    await expect(page).toHaveURL(/\/privacy$/);
    await expect(page.getByRole('heading', { level: 1 })).toHaveText(/Privacy notice|Aviso de privacidad/);

    await page.getByRole('button', { name: 'English' }).click();
    await expect(page.getByRole('heading', { level: 1 })).toHaveText('Privacy notice');
    await expect(page.getByText('personal and household purposes')).toBeVisible();

    await page.getByRole('button', { name: 'Español' }).click();
    await expect(page.getByRole('heading', { level: 1 })).toHaveText('Aviso de privacidad');
    await expect(page.locator('article')).toHaveAttribute('lang', 'es');

    await page.getByRole('navigation', { name: 'Legal' }).getByRole('link', { name: 'Terms' }).click();
    await expect(page).toHaveURL(/\/terms$/);
    await expect(page.getByRole('heading', { level: 1 })).toHaveText(/Terms of use|Condiciones de uso/);
  });

  test('are linked from the sign-in page, which stays where it was', async ({ page }) => {
    await page.goto('/login');
    await page.getByRole('navigation', { name: 'Legal' }).getByRole('link', { name: 'Privacy' }).click();
    await expect(page).toHaveURL(/\/privacy$/);
    expect((await page.request.get('/auth/me')).status()).toBe(401);
  });
});
