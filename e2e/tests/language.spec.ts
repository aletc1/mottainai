import { expect, test } from '@playwright/test';

// The language comes from the browser until the person chooses one; the choice is the only thing the app keeps in the browser's storage.
test.describe('language', () => {
  test.describe('a Spanish browser', () => {
    test.use({ locale: 'es-ES' });

    test('opens the app in Spanish, with nothing stored until a choice is made', async ({ page }) => {
      await page.goto('/privacy');
      await expect(page.getByRole('heading', { level: 1 })).toHaveText('Aviso de privacidad');
      await expect(page.locator('html')).toHaveAttribute('lang', 'es');
      expect(await page.evaluate(() => Object.keys(localStorage))).toEqual([]);
    });
  });

  test('an English browser opens in English, and an explicit choice is remembered', async ({ page }) => {
    await page.goto('/login');
    await expect(page.locator('html')).toHaveAttribute('lang', 'en');
    await expect(page.getByRole('link', { name: /Continue with/ }).first()).toBeVisible();

    await page.getByRole('button', { name: 'Language / Idioma' }).click();
    await page.getByRole('menuitemradio', { name: 'Español' }).click();
    await expect(page.getByRole('link', { name: /Continuar con/ }).first()).toBeVisible();

    await page.reload();
    await expect(page.locator('html')).toHaveAttribute('lang', 'es');
    await expect(page.getByRole('link', { name: /Continuar con/ }).first()).toBeVisible();
  });
});
