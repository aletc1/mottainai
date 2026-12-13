export type Language = 'en' | 'es';

export const LANGUAGES: readonly { code: Language; label: string }[] = [
  { code: 'en', label: 'English' },
  { code: 'es', label: 'Español' }
];

const STORAGE_KEY = 'mottainai.lang';

function isLanguage(value: unknown): value is Language {
  return value === 'en' || value === 'es';
}

function stored(): Language | null {
  try {
    const value = localStorage.getItem(STORAGE_KEY);
    return isLanguage(value) ? value : null;
  } catch {
    return null; // storage blocked (private mode): the browser's language still applies
  }
}

/** The person's own choice first, then the browser's languages in their order of preference, then English. */
export function detectLanguage(): Language {
  const chosen = stored();
  if (chosen) return chosen;
  const preferred = typeof navigator === 'undefined' ? [] : [...(navigator.languages ?? []), navigator.language];
  for (const tag of preferred) {
    const base = tag?.toLowerCase().split('-')[0];
    if (isLanguage(base)) return base;
  }
  return 'en';
}

let current: Language = detectLanguage();
const listeners = new Set<() => void>();

function applyToDocument() {
  if (typeof document !== 'undefined') document.documentElement.lang = current;
}

/** Reads the stored choice or the browser's language and tells the document. Called once before the first render. */
export function initLanguage(): void {
  current = detectLanguage();
  applyToDocument();
}

export function getLanguage(): Language {
  return current;
}

/** Changes the language of the whole app and remembers it on this device. */
export function setLanguage(language: Language): void {
  try {
    localStorage.setItem(STORAGE_KEY, language);
  } catch {
    // The choice then lasts only until the page is reloaded.
  }
  current = language;
  applyToDocument();
  listeners.forEach((listener) => listener());
}

/** Forgets the stored choice and goes back to detection. For tests and "reset". */
export function resetLanguage(): void {
  try {
    localStorage.removeItem(STORAGE_KEY);
  } catch {
    // nothing to forget
  }
  current = detectLanguage();
  applyToDocument();
  listeners.forEach((listener) => listener());
}

export function subscribeLanguage(listener: () => void): () => void {
  listeners.add(listener);
  return () => listeners.delete(listener);
}
