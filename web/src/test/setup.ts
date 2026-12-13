import '@testing-library/jest-dom/vitest';
import { cleanup } from '@testing-library/react';
import { afterEach, beforeEach } from 'vitest';
import { resetLanguage } from '@/lib/i18n/language';

// Recharts measures its container; jsdom has no layout, so give the observer something to report.
class ResizeObserverStub {
  observe() {}
  unobserve() {}
  disconnect() {}
}
globalThis.ResizeObserver ??= ResizeObserverStub;

// Every test starts in English, whatever the one before it chose.
beforeEach(() => resetLanguage());
afterEach(() => {
  cleanup();
  localStorage.clear();
});
