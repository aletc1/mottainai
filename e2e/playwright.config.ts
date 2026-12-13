import { defineConfig, devices } from '@playwright/test';

// Browser tests against the real application, a real PostgreSQL and a MOCK OpenID Connect provider (see compose.yaml and scripts/start-stack.sh).
// No real Google or Microsoft is ever involved.
export default defineConfig({
  testDir: './tests',
  // The tests of a file tell one story (create the family, invite, accept, ...) and share its state.
  fullyParallel: false,
  workers: 1,
  forbidOnly: !!process.env.CI,
  retries: 0,
  reporter: process.env.CI ? [['list'], ['html', { open: 'never' }]] : 'list',
  globalTeardown: './global-teardown.ts',
  use: {
    baseURL: 'http://localhost:5381',
    // The specs read English; the language of the browser decides the language of the app, so pin it.
    locale: 'en-US',
    trace: 'retain-on-failure'
  },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'] } }],
  webServer: {
    command: 'sh ./scripts/start-stack.sh',
    url: 'http://localhost:5381/api/health',
    timeout: 300_000,
    reuseExistingServer: !!process.env.E2E_REUSE,
    stdout: 'ignore',
    stderr: 'pipe'
  }
});
