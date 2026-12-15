import { describe, expect, it } from 'vitest';
import { en } from '@/lib/i18n/messages/en';
import { es } from '@/lib/i18n/messages/es';
import { buildFacts, type CheckFacts } from './check-facts';
import keysSource from '../../../../../src/Mottainai.Web/Application/Market/Checks/CheckKeys.cs?raw';
import screenKeysSource from '../../../../../src/Mottainai.Web/Application/Market/Checks/ScreenKeys.cs?raw';

type Line = { name: string; sentence: (f: CheckFacts) => string; why: string };
type Checks = typeof en.market.checks;

/** The keys the server stores: the dictionaries have exactly these, so a new check cannot ship without its sentence. */
const serverKeys = [...keysSource.matchAll(/public const string \w+ = "([a-z0-9-]+)";/g)].map((m) => m[1]);

/** The criteria of the initial screen the server stores: the dictionaries have exactly these, so a criterion cannot ship without its sentence. */
const screenKeys = [...screenKeysSource.matchAll(/public const string \w+ = "([a-z0-9-]+)";/g)].map((m) => m[1]);

const LEVELS = ['Ok', 'Warn', 'Alert', 'Info', 'NoData', 'NotApplicable'] as const;

/** Figures that read 1.5 and labels that read EUR, with the labels a sentence branches on set one way or the other. */
const facts = (level: (typeof LEVELS)[number], labels: Record<string, string>, reason: string | null): CheckFacts => {
  const figures = new Proxy({} as Record<string, number>, { get: () => 1.5 });
  const all = new Proxy(labels, { get: (target, name: string) => target[name] ?? 'EUR' });
  return buildFacts({ level, reason, figures, labels: all, notes: [] });
};

const variants: Record<string, string>[] = [
  {},
  { peers: 'all' },
  { basis: 'filed' },
  { edge: 'opening' },
  { edge: 'closing' }
];
const reasons = [null, 'net-cash', 'ebitda-not-positive', 'no-dividend', 'fcf-not-positive', 'no-price'];

/** Every sentence a person can read in the checks, in one language. */
function everyText(c: Checks): string[] {
  const texts: string[] = [
    c.title,
    c.info,
    ...c.fixedNotes,
    ...Object.values(c.questions),
    c.reference.notSet,
    c.origin.title
  ];
  for (const [key, line] of Object.entries(c.lines as Record<string, Line>)) {
    texts.push(line.name, line.why);
    for (const level of LEVELS)
      for (const variant of variants)
        for (const reason of reasons) texts.push(line.sentence(facts(level, variant, reason)));
    void key;
  }
  const k = c.checklist;
  texts.push(
    k.tab,
    k.byQuestion,
    k.intro,
    k.key.title,
    ...Object.values(k.key.names),
    k.screen.title,
    k.screen.intro,
    k.screen.none,
    ...Object.values(k.screen.outcomes),
    k.screen.summary({ met: 6, notMet: 1, noData: 2, notApplicable: 1 }),
    k.items.title,
    k.items.intro,
    k.items.forYou,
    k.items.notAnalysed,
    k.items.askClaude,
    ...Object.values(k.items.claudeMarks),
    ...k.notes
  );
  for (const entry of Object.values(k.items.list) as { title: string; hint?: string }[])
    texts.push(entry.title, ...(entry.hint ? [entry.hint] : []));
  for (const entry of Object.values(k.screen.criteria) as { name: string; sentence: (f: CheckFacts) => string }[]) {
    texts.push(entry.name);
    for (const level of ['Ok', 'Warn'] as const)
      for (const variant of variants)
        for (const reason of reasons) texts.push(entry.sentence(facts(level, variant, reason)));
  }
  for (const reason of [
    'no-funnel-region',
    'not-evaluated',
    'no-price',
    'no-accounts',
    'no-eps',
    'negative-eps',
    'no-history',
    'few-pe-points',
    'few-years',
    'no-revenue',
    'no-quality',
    'no-net-debt',
    'no-ebitda',
    'no-shares',
    'no-dividend-data',
    'no-fcf',
    'few-region-peers',
    'no-equity',
    'negative-equity',
    'no-operating-income',
    'no-net-income',
    'invested-capital-not-positive',
    'non-positive-base',
    'growth-not-positive',
    'fcf-not-positive',
    'no-interest-expense',
    'not-in-funnel:fcf-positive',
    'no-valuation:negative-eps',
    'no-valuation:fx'
  ])
    texts.push(c.reason(reason, (rule) => rule));
  texts.push(c.notApplicable('financial'), c.notApplicable(null));
  const names = (key: string) => key;
  for (const note of [
    'personal-use-source',
    'sector:draft-map',
    'sector:manual',
    'sector:wikidata',
    'not-enough-data:fcf-years',
    'figure:ebitda:derived',
    'figure:netDebt:inferred'
  ])
    texts.push(c.origin.note(note, names));
  for (const line of ['closed', 'break', 'edge', 'unavailable', 'coreSatellite'] as const)
    for (const variant of variants) texts.push(c.order[line](facts('Info', variant, null)));
  texts.push(c.summary(3, 2, 6, 1), c.reference.set('2,50 %', 'T-bill', '15/12/2026'));
  return texts;
}

describe('the checks dictionaries', () => {
  it('have exactly the keys of the checks the server stores', () => {
    expect(serverKeys.length).toBeGreaterThanOrEqual(16);
    expect(Object.keys(en.market.checks.lines).sort()).toEqual([...serverKeys].sort());
    expect(Object.keys(es.market.checks.lines).sort()).toEqual([...serverKeys].sort());
  });

  it('have a sentence for exactly the criteria of the initial screen the server stores', () => {
    expect(screenKeys).toHaveLength(9);
    expect(Object.keys(en.market.checks.checklist.screen.criteria).sort()).toEqual([...screenKeys].sort());
    expect(Object.keys(es.market.checks.checklist.screen.criteria).sort()).toEqual([...screenKeys].sort());
    // Thirteen questions, in both languages.
    expect(Object.keys(en.market.checks.checklist.items.list)).toHaveLength(13);
    expect(Object.keys(es.market.checks.checklist.items.list)).toEqual(
      Object.keys(en.market.checks.checklist.items.list)
    );
  });

  it('ask the six questions in the words the product uses', () => {
    expect(Object.values(es.market.checks.questions)).toEqual([
      '¿Está cara?',
      '¿Es un buen negocio?',
      '¿Está creciendo?',
      '¿Puede con su deuda?',
      '¿Es arriesgada?',
      '¿Son fiables los datos?'
    ]);
    expect(es.market.checks.fixedNotes).toEqual([
      'Información general, no asesoramiento.',
      'La rentabilidad pasada no garantiza la futura.'
    ]);
  });

  it('never tell anyone what to do with their money', () => {
    const advice: Record<'en' | 'es', RegExp> = {
      en: /\b(buy|sell|hold|recommend\w*|target|should|must|suitable|avoid|good investment)\b/i,
      es: /\b(compra|comprar|vende|recomend\w*|objetivo|deberías|debes|conviene|adecuad[ao]|evita|buena inversión)\b/i
    };
    for (const [language, checks] of [
      ['en', en.market.checks],
      ['es', es.market.checks]
    ] as const) {
      const texts = everyText(checks);
      expect(texts.length).toBeGreaterThan(300);
      for (const text of texts) expect(text, `${language}: ${text}`).not.toMatch(advice[language]);
    }
  });

  it('give every check a two-sentence reason it matters', () => {
    for (const checks of [en.market.checks, es.market.checks])
      for (const [key, line] of Object.entries(checks.lines as Record<string, Line>))
        expect(line.why.split(/(?<=[.!?])\s+/).length, key).toBe(2);
  });

  it('write a sentence for every level that carries figures, and none that is empty by accident', () => {
    for (const checks of [en.market.checks, es.market.checks])
      for (const [key, line] of Object.entries(checks.lines as Record<string, Line>)) {
        if (key === 'origin') continue;
        for (const level of ['Ok', 'Warn', 'Alert'] as const)
          expect(line.sentence(facts(level, {}, null)).length, `${key} ${level}`).toBeGreaterThan(10);
      }
  });
});
