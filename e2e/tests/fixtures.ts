import { expect, test as base } from '@playwright/test';

export * from '@playwright/test';

/**
 * Every browser context any spec opens is watched for Content-Security-Policy violations (S11: the policy has no 'unsafe-inline'). A page that breaks under it,
 * a chart for example, fails the run with the violation text. The listener is on the context, so pages opened later by a spec are covered too.
 */
export const test = base.extend<object, { cspGuard: void }>({
  cspGuard: [
    async ({ browser }, use) => {
      const violations: string[] = [];
      const original = browser.newContext.bind(browser);
      browser.newContext = async (...args: Parameters<typeof original>) => {
        const context = await original(...args);
        context.on('console', (message) => {
          if (/content security policy/i.test(message.text())) violations.push(message.text());
        });
        return context;
      };
      await use();
      browser.newContext = original;
      expect(violations, 'Content-Security-Policy violations seen in the browser').toEqual([]);
    },
    { scope: 'worker', auto: true }
  ]
});
