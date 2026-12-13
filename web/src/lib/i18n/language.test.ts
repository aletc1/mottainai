import { afterEach, describe, expect, it, vi } from 'vitest';
import { detectLanguage, getLanguage, initLanguage, resetLanguage, setLanguage, subscribeLanguage } from './language';

function browserLanguages(languages: string[]) {
  vi.spyOn(navigator, 'languages', 'get').mockReturnValue(languages);
  vi.spyOn(navigator, 'language', 'get').mockReturnValue(languages[0] ?? '');
}

describe('language', () => {
  afterEach(() => {
    vi.restoreAllMocks();
    resetLanguage();
  });

  it('follows the browser: the first of its languages that the app has', () => {
    browserLanguages(['es-ES', 'en']);
    expect(detectLanguage()).toBe('es');
    browserLanguages(['fr-FR', 'es-MX', 'en-GB']);
    expect(detectLanguage()).toBe('es');
    browserLanguages(['en-GB']);
    expect(detectLanguage()).toBe('en');
  });

  it('falls back to English when the browser asks for nothing the app has', () => {
    browserLanguages(['fr-FR', 'de']);
    expect(detectLanguage()).toBe('en');
  });

  it('prefers the person’s own choice to the browser’s', () => {
    browserLanguages(['es-ES']);
    setLanguage('en');
    expect(detectLanguage()).toBe('en');
  });

  it('stores nothing until the person chooses', () => {
    browserLanguages(['es-ES']);
    initLanguage();
    expect(getLanguage()).toBe('es');
    expect(localStorage.length).toBe(0);
    setLanguage('es');
    expect(localStorage.length).toBe(1);
  });

  it('tells the document and its listeners when the language changes', () => {
    const listener = vi.fn();
    const unsubscribe = subscribeLanguage(listener);
    setLanguage('es');
    expect(document.documentElement.lang).toBe('es');
    expect(listener).toHaveBeenCalledTimes(1);
    unsubscribe();
    setLanguage('en');
    expect(listener).toHaveBeenCalledTimes(1);
    expect(document.documentElement.lang).toBe('en');
  });

  it('ignores a stored value it does not know', () => {
    localStorage.setItem('mottainai.lang', 'klingon');
    browserLanguages(['en-GB']);
    expect(detectLanguage()).toBe('en');
  });
});
