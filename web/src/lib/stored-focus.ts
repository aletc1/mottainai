import type { FocusList } from '@/hooks/data/market-focus';

/**
 * The last list of "En el foco" the person loaded, kept in this browser so the page can show it when the device is offline. It is public market data, the same for everyone (the family's own
 * "analysed on" marks are never stored), and it goes only to this device. It is listed on the privacy notice and removed when the person signs out.
 */
const KEY = 'mottainai.market.focus.last';

/** Goes up when the shape of a list changes, so a copy written by an older build is dropped instead of drawn. */
const VERSION = 1;

export interface StoredFocus {
  version: number;
  /** The scope as it was asked for. */
  scope: string;
  /** When it was loaded (ISO). */
  loadedAt: string;
  list: FocusList;
}

/** Remembers a list, without anything that belongs to the family. Storage that is blocked or full is not an error: the offline copy is only a courtesy. */
export function saveStoredFocus(scope: string, list: FocusList, now: Date = new Date()): void {
  const publicList: FocusList = { ...list, items: list.items.map((item) => ({ ...item, analysis: null })) };
  const value: StoredFocus = { version: VERSION, scope, loadedAt: now.toISOString(), list: publicList };
  try {
    localStorage.setItem(KEY, JSON.stringify(value));
  } catch {
    // nothing to do
  }
}

export function loadStoredFocus(): StoredFocus | null {
  try {
    const raw = localStorage.getItem(KEY);
    if (!raw) return null;
    const value = JSON.parse(raw) as Partial<StoredFocus>;
    if (
      value.version !== VERSION ||
      typeof value.scope !== 'string' ||
      typeof value.loadedAt !== 'string' ||
      !Array.isArray(value.list?.items) ||
      !value.list?.run ||
      !value.list.data
    ) {
      return null;
    }
    return value as StoredFocus;
  } catch {
    return null;
  }
}

export function clearStoredFocus(): void {
  try {
    localStorage.removeItem(KEY);
  } catch {
    // nothing to do
  }
}
