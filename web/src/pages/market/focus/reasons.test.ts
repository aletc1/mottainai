import { describe, expect, it } from 'vitest';
import type { FocusReason } from '@/hooks/data/market-focus';
import { en } from '@/lib/i18n/messages/en';
import { es } from '@/lib/i18n/messages/es';
import { parameters } from '@/test/focus-fixtures';
import { movementReason, ruleCondition, stoppedSentence, missingWhat } from '@/pages/market/focus/reasons';
import { quotedText } from '@/pages/market/focus/quoted-text';
import engineText from '../../../../../src/Mottainai.Web/Application/Market/Funnel/FunnelEngine.cs?raw';
import valuationText from '../../../../../src/Mottainai.Web/Application/Market/Funnel/ValuationCalculator.cs?raw';

const q = quotedText(parameters);

// The rules of the engine are the source of truth: a new rule that stops a company fails here until both dictionaries say it in words.
const stops = [...engineText.matchAll(/new Failure\(FunnelReason\.(Filter|Data), "([a-z-]+)"/g)].map((m) => ({
  reason: m[1],
  rule: m[2]
}));
// The two exclusions take their code from the taxonomy's `funnel` group (`excluded-financial`, `excluded-reit`).
const filterRules = [
  ...new Set([...stops.filter((s) => s.reason === 'Filter').map((s) => s.rule), 'excluded-financial', 'excluded-reit'])
];
const dataRules = [...new Set(stops.filter((s) => s.reason === 'Data').map((s) => s.rule))];
const valuationReasons = [
  ...new Set([...valuationText.matchAll(/ValuationRange\.None\("([a-z-]+)"/g)].map((m) => m[1])),
  'stopped-before-valuation'
];

describe.each([
  ['en', en],
  ['es', es]
] as const)('the reason sentences in %s', (_language, t) => {
  it('read the engine and find the rules it has', () => {
    expect(filterRules.length).toBeGreaterThanOrEqual(11);
    expect(dataRules.length).toBeGreaterThanOrEqual(12);
    expect(valuationReasons.length).toBeGreaterThanOrEqual(6);
  });

  it('have a sentence for every rule that stops a company', () => {
    for (const rule of filterRules) expect(ruleCondition(rule, q, t), `filter ${rule}`).toBeTruthy();
    for (const rule of dataRules) expect(missingWhat(rule, q, t), `data ${rule}`).toBeTruthy();
  });

  it('have a sentence for every reason a valuation range is missing', () => {
    for (const reason of valuationReasons) {
      const entry = (t.market.focus.bar.reasons as Record<string, unknown>)[reason];
      expect(entry, reason).toBeTruthy();
      expect(typeof entry === 'function' ? (entry as (q: unknown) => string)(q) : entry).toBeTruthy();
    }
  });

  it('have no sentence for a rule the engine does not have', () => {
    const known = new Set([...filterRules, ...dataRules]);
    for (const key of [
      ...Object.keys(t.market.focus.reasons.conditions),
      ...Object.keys(t.market.focus.reasons.missing)
    ])
      expect(known.has(key), key).toBe(true);
  });

  it('say every reason of a movement without leaving a code on the screen', () => {
    for (const [reason, detail] of [
      ['Score', null],
      ['Score', 'sector-cap'],
      ['Score', 'left-scope'],
      ['Data', 'not-evaluated'],
      ['Params', null],
      ['Params', 'score'],
      ['Params', 'score:sector-cap'],
      ...filterRules.map((rule) => ['Filter', rule]),
      ...dataRules.map((rule) => ['Data', rule]),
      ...filterRules.map((rule) => ['Params', `filter:${rule}`]),
      ...dataRules.map((rule) => ['Params', `data:${rule}`])
    ] as [FocusReason, string | null][]) {
      const sentence = movementReason(reason, detail, q, t);
      expect(sentence, `${reason}/${detail}`).toBeTruthy();
      expect(sentence, `${reason}/${detail}`).not.toBe(t.market.focus.reasons.unknown);
      expect(sentence, `${reason}/${detail}`).not.toMatch(/[a-z]+-[a-z]+/); // no rule code such as net-debt-ebitda
    }
  });

  it('say the reason of a company that is not in the ranking, for the asset page', () => {
    expect(stoppedSentence('Filter', 'dilution', q, t)).toBe(
      t.market.focus.reasons.failsFilterNow(ruleCondition('dilution', q, t)!)
    );
    expect(stoppedSentence('Data', 'ebitda', q, t)).toBe(
      t.market.focus.reasons.missingData(missingWhat('ebitda', q, t)!)
    );
    expect(stoppedSentence('Filter', 'made-up', q, t)).toBe(t.market.focus.reasons.unknown);
  });
});

describe('the numbers in a sentence', () => {
  it('come from the run’s parameters, not from the text', () => {
    const strict = quotedText({
      ...parameters,
      maxNetDebtToEbitda: 4,
      maxPerSectorGlobal: 3,
      maxShareGrowth: 0.05,
      maxAccountsAgeMonths: 12
    });
    expect(movementReason('Filter', 'net-debt-ebitda', strict, en)).toBe(
      'it no longer meets: its net debt is more than 4 times its EBITDA'
    );
    expect(movementReason('Filter', 'net-debt-ebitda', q, en)).toBe(
      'it no longer meets: its net debt is more than 3 times its EBITDA'
    );
    expect(movementReason('Score', 'sector-cap', strict, en)).toBe('the limit of 3 companies per sector left it out');
    expect(movementReason('Filter', 'dilution', strict, en)).toContain('5 %');
    expect(movementReason('Filter', 'stale-accounts', strict, en)).toContain('12 months');
  });

  it('read like the examples of the design', () => {
    expect(movementReason('Score', null, q, es)).toBe('bajó su puntuación');
    expect(movementReason('Filter', 'net-debt-ebitda', q, es)).toBe(
      'ya no cumple: su deuda neta es superior a 3 veces su EBITDA'
    );
    expect(movementReason('Data', 'free-cash-flow', q, es)).toBe('faltan datos de caja libre');
    expect(movementReason('Params', null, q, es)).toBe('cambiaron los parámetros del embudo');
    expect(movementReason('Score', 'sector-cap', q, es)).toBe('el límite de 5 por sector la dejó fuera');
  });

  it('tell the original reason inside a parameters change', () => {
    expect(movementReason('Params', 'filter:dilution', q, en)).toMatch(
      /^the screen’s parameters changed \(it no longer meets: its share count grows/
    );
  });
});
