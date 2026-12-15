import { describe, expect, it } from 'vitest';
import { en } from '@/lib/i18n/messages/en';
import { es } from '@/lib/i18n/messages/es';
import { parameters } from '@/test/focus-fixtures';
import { quotedText } from '@/pages/market/focus/quoted-text';

// Every text of "En el foco", whatever its language: the sentences that take arguments are called with samples (an array that also carries the quoted numbers works as a list, a string and an object), and with numbers for the plurals.
const sample = Object.assign(['a', 'b'], quotedText(parameters));

function everyText(value: unknown, into: string[] = []): string[] {
  if (typeof value === 'string') into.push(value);
  else if (typeof value === 'function') {
    for (const arg of [sample, 0, 1, 2, null]) {
      for (const args of [[arg], [arg, arg], [arg, arg, arg], [arg, arg, arg, arg, arg]]) {
        try {
          everyText((value as (...a: unknown[]) => unknown)(...args), into);
        } catch {
          // a text that expects another kind of argument: another sample covers it
        }
      }
    }
  } else if (Array.isArray(value)) for (const entry of value) everyText(entry, into);
  else if (value && typeof value === 'object') for (const entry of Object.values(value)) everyText(entry, into);
  return into;
}

// The fixed notes say "not a recommendation" and "not a target price" on purpose: only those exact negations are allowed to name the word.
const NEGATED: Record<'en' | 'es', RegExp> = {
  en: /not a recommendation|not a target price/gi,
  es: /no una recomendación|no un precio objetivo/gi
};
const ADVICE: Record<'en' | 'es', RegExp> = {
  en: /\b(buy|sell|hold|recommend\w*|target|should|must|suitable|avoid|good investment|signals?)\b/i,
  es: /\b(compra|comprar|vende|recomend\w*|objetivo|deberías|debes|conviene|adecuad[ao]|evita|buena inversión|señal(es)?)\b/i
};

describe.each([
  ['en', en],
  ['es', es]
] as const)('the texts of "En el foco" in %s', (language, t) => {
  const texts = everyText(t.market.focus);

  it('are many, so the walk really reached them', () => {
    expect(texts.length).toBeGreaterThan(250);
  });

  it('never tell anyone what to do with their money', () => {
    for (const text of texts)
      expect(text.replace(NEGATED[language], ''), `${language}: ${text}`).not.toMatch(ADVICE[language]);
  });

  it('never say the wrong names for the lists', () => {
    for (const text of texts) expect(text, text).not.toMatch(/recomendad|recommended|\bpick\b/i);
  });
});

describe('the fixed notes', () => {
  it('say what the design asks, in both languages', () => {
    expect(es.market.focus.fixedNotes).toEqual([
      'Información general, no asesoramiento.',
      'Una lista calculada con reglas fijas e iguales para todos, no una recomendación.',
      'La rentabilidad pasada no garantiza la futura.'
    ]);
    expect(en.market.focus.fixedNotes).toHaveLength(3);
    expect(es.market.focus.block.rangeNote).toBe('Un rango calculado con reglas fijas, no un precio objetivo.');
  });
});
