import { expect, type Page } from '@playwright/test';

/** The consumer-account tenant Microsoft gives every personal account. */
export const MICROSOFT_PERSONAL_TENANT = '9188040d-6c67-4c5b-b112-36a304b66dad';

type Claims = Record<string, string | boolean>;

/**
 * Signs in through the MOCK provider's interactive page: the test types the subject and the claims the real provider would put in the id_token.
 * `button` is the sign-in button of the app's own page.
 */
export async function signInThroughMock(
  page: Page,
  button: 'Continue with Google' | 'Continue with Microsoft' | 'Continuar con Google' | 'Continuar con Microsoft',
  subject: string,
  claims: Claims
) {
  await page.getByRole('link', { name: button }).click();
  await page.waitForURL(/localhost:8099/);
  await page.locator('input[name=username]').fill(subject);
  await page.locator('textarea[name=claims]').fill(JSON.stringify(claims));
  await page.locator('input[type=submit]').click();
}

export const googleClaims = (email: string, name: string): Claims => ({ email, email_verified: true, name });

export const microsoftClaims = (oid: string, email: string, name: string): Claims => ({
  tid: MICROSOFT_PERSONAL_TENANT,
  oid,
  email,
  name
});

/** A compact JWT (three base64url parts starting with the usual JSON header). */
export const JWT_PATTERN = /eyJ[\w-]{8,}\.[\w-]{8,}\.[\w-]*/;

export async function expectSignedOut(page: Page) {
  const response = await page.request.get('/auth/me');
  expect(response.status()).toBe(401);
  expect(response.headers()['content-type']).toContain('application/problem+json');
}
