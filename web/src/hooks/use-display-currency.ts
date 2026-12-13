import { useCallback, useSyncExternalStore } from 'react';

export type DisplayCurrency = 'EUR' | 'USD';

const KEY = 'mottainai.market.currency';
const listeners = new Set<() => void>();
/** What was chosen when storage is blocked: it lasts until the page is closed. */
let memory: DisplayCurrency | null = null;

function read(): DisplayCurrency {
  try {
    return localStorage.getItem(KEY) === 'USD' ? 'USD' : 'EUR';
  } catch {
    return memory ?? 'EUR';
  }
}

function subscribe(listener: () => void) {
  listeners.add(listener);
  window.addEventListener('storage', listener);
  return () => {
    listeners.delete(listener);
    window.removeEventListener('storage', listener);
  };
}

/** The € / $ toggle of the market pages. A preference only: it is kept in this browser and goes to the API as `currency=`. */
export function useDisplayCurrency(): [DisplayCurrency, (value: DisplayCurrency) => void] {
  const value = useSyncExternalStore(subscribe, read, () => 'EUR' as DisplayCurrency);
  const set = useCallback((next: DisplayCurrency) => {
    try {
      localStorage.setItem(KEY, next);
    } catch {
      memory = next;
    }
    listeners.forEach((listener) => listener());
  }, []);
  return [value, set];
}
