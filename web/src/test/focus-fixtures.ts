import { vi } from 'vitest';
import type {
  FocusChanges,
  FocusItem,
  FocusList,
  FocusMovement,
  FunnelQuotedParameters,
  FunnelRuns,
  InstrumentFunnel
} from '@/hooks/data/market-focus';

/** The defaults of the screen, as a run stores them: what the sentences quote. */
export const parameters: FunnelQuotedParameters = {
  minMarketCapEur: 300_000_000,
  minYears: 4,
  maxPriceAgeDays: 7,
  maxAccountsAgeMonths: 18,
  fcfWindow: 5,
  fcfPositiveYears: 4,
  maxNetDebtToEbitda: 3,
  maxShareGrowth: 0.02,
  shareGrowthYears: 3,
  minPeers: 15,
  focusSize: 30,
  maxPerSectorGlobal: 5,
  discountRate: 0.09,
  valuationYears: 5,
  minEpsYears: 3
};

export const run = {
  id: '0192f0f0-0000-7000-8000-000000000002',
  asOf: '2026-12-14T05:00:00Z',
  paramsVersion: 2,
  paramsHash: 'abc'
};
export const earlierRun = {
  id: '0192f0f0-0000-7000-8000-000000000001',
  asOf: '2026-12-07T05:00:00Z',
  paramsVersion: 1,
  paramsHash: 'def'
};

export const standing = (inFocus = true) => ({
  inFocus,
  since: inFocus ? '2026-11-02T05:00:00Z' : null,
  consecutiveRuns: inFocus ? 6 : 0,
  timesEntered: inFocus ? 1 : 0
});

export const item = (over: Partial<FocusItem> & Pick<FocusItem, 'key' | 'name' | 'rank'>): FocusItem => ({
  globalRank: over.rank,
  isin: null,
  ticker: null,
  logoUrl: null,
  region: 'Europe',
  country: 'ES',
  sectorKey: 'health',
  industryKey: null,
  score: 81.5,
  qualityPct: 90,
  pricePct: 73,
  valuationPosition: 'withinRange',
  impliedReturn: 0.083,
  valuationCurrency: 'EUR',
  range: { pessimistic: 8, base: 12, optimistic: 15, price: 10, currency: 'EUR' },
  priceAt: '2026-12-12T16:00:00Z',
  movement: null,
  global: standing(),
  inRegion: standing(),
  checks: { total: { alerts: 1, warnings: 2, ok: 5, info: 0, noData: 0 }, perQuestion: {} as never },
  analysis: null,
  ...over
});

export const list = (over: Partial<FocusList> = {}): FocusList => ({
  run,
  data: {
    fundamentalsAsOf: {
      US: { oldest: '2026-12-01T00:00:00Z', newest: '2026-12-13T00:00:00Z' },
      Europe: { oldest: '2026-12-02T00:00:00Z', newest: '2026-12-13T00:00:00Z' }
    },
    pricesAsOf: {
      US: { oldest: '2026-12-11T00:00:00Z', newest: '2026-12-12T00:00:00Z' },
      Europe: { oldest: '2026-12-11T00:00:00Z', newest: '2026-12-12T00:00:00Z' }
    },
    rankedRegions: ['US', 'Europe'],
    parameters
  },
  scope: 'global',
  size: 30,
  maxPerSector: 5,
  ranked: 40,
  items: [
    item({
      key: 'ES0000000001',
      name: 'Alfa Salud',
      rank: 1,
      ticker: 'ALF',
      movement: {
        key: 'ES0000000001',
        name: 'Alfa Salud',
        change: 'Entered',
        previousRank: null,
        newRank: 1,
        newStage: null,
        reason: 'Score',
        detail: null
      }
    }),
    item({
      key: 'ES0000000002',
      name: 'Beta Energía',
      rank: 2,
      sectorKey: 'energy',
      movement: {
        key: 'ES0000000002',
        name: 'Beta Energía',
        change: 'Moved',
        previousRank: 7,
        newRank: 2,
        newStage: null,
        reason: 'Score',
        detail: null
      }
    }),
    item({
      key: 'ES0000000003',
      name: 'Gamma Sin Rango',
      rank: 3,
      range: null,
      valuationPosition: null,
      impliedReturn: null,
      analysis: { savedAt: '2026-12-10T10:00:00Z', outOfDate: false }
    })
  ],
  hiddenByFilter: 0,
  ...over
});

export const movement = (
  over: Partial<FocusMovement> & Pick<FocusMovement, 'key' | 'name' | 'change'>
): FocusMovement => ({
  previousRank: null,
  newRank: null,
  newStage: null,
  reason: 'Score',
  detail: null,
  ...over
});

export const changes = (movements: FocusMovement[], previous: FocusChanges['previous'] = earlierRun): FocusChanges => ({
  run,
  previous,
  scope: 'global',
  movements
});

export const runs = (over: Partial<FunnelRuns> = {}): FunnelRuns => ({
  runs: [
    { id: run.id, asOf: run.asOf, paramsVersion: 2, evaluated: 2000, scored: 1834 },
    { id: earlierRun.id, asOf: earlierRun.asOf, paramsVersion: 1, evaluated: 1990, scored: 1820 }
  ],
  lastAttempt: { status: 'Succeeded', at: '2026-12-14T05:10:00Z' },
  indexKeys: [],
  ...over
});

export const funnel = (over: Partial<InstrumentFunnel> = {}): InstrumentFunnel => ({
  run,
  data: list().data,
  key: 'ES0000000001',
  name: 'Alfa Salud',
  region: 'Europe',
  country: 'ES',
  sectorKey: 'health',
  industryKey: null,
  classificationOrigin: 'Yahoo',
  stage: 5,
  reason: null,
  failedRule: null,
  failedValue: null,
  ratios: {
    quality: 0.12,
    fcfYield: 0.06,
    evEbitda: 9.5,
    netDebtEbitda: 1.2,
    shareGrowth: 0.004,
    pe: 14.2,
    fcfCv: 0.2,
    qualityPct: 82,
    fcfYieldPct: 64,
    evEbitdaPct: 71,
    pricePct: 67,
    score: 74.5,
    peerLevel: 'sector'
  },
  globalRank: 12,
  valuation: {
    reason: null,
    currency: 'EUR',
    eps: 1.2,
    epsBasis: 'reported',
    epsYears: 4,
    peSource: 'own',
    pessimistic: { growth: 0.02, exitPe: 10, epsAtEnd: 1.3, value: 8 },
    base: { growth: 0.07, exitPe: 13, epsAtEnd: 1.7, value: 12 },
    optimistic: { growth: 0.12, exitPe: 16, epsAtEnd: 2.1, value: 15 },
    price: 10,
    priceReturn: 0.1,
    impliedReturn: 0.083,
    dividendYield: 0.02,
    position: 'withinRange'
  },
  metrics: {
    figures: {
      operatingIncome: {
        value: 120,
        fiscalYear: 2025,
        currency: 'EUR',
        source: 'yahoo-fundamentals',
        fetchedAt: '2026-12-10T00:00:00Z',
        basis: 'reported'
      },
      totalAssets: {
        value: 1000,
        fiscalYear: 2025,
        currency: 'EUR',
        source: 'yahoo-fundamentals',
        fetchedAt: '2026-12-10T00:00:00Z',
        basis: 'reported'
      },
      freeCashFlow: {
        value: 80,
        fiscalYear: 2025,
        currency: 'EUR',
        source: 'yahoo-fundamentals',
        fetchedAt: '2026-12-10T00:00:00Z',
        basis: 'operating-cash-flow-minus-capex'
      }
    },
    fcfByYear: [],
    fcfRule: '3/4',
    marketCap: 1_000_000_000,
    marketCapCurrency: 'EUR',
    marketCapAt: '2026-12-12T00:00:00Z',
    price: 10,
    priceCurrency: 'EUR',
    priceAt: '2026-12-12T00:00:00Z',
    accountsCurrency: 'EUR'
  },
  global: standing(),
  inRegion: standing(),
  history: [
    { asOf: '2026-12-14T05:00:00Z', stage: 5, reason: null, failedRule: null, globalRank: 12 },
    { asOf: '2026-12-07T05:00:00Z', stage: 2, reason: 'Filter', failedRule: 'dilution', globalRank: null },
    { asOf: '2026-11-30T05:00:00Z', stage: 5, reason: null, failedRule: null, globalRank: 20 }
  ],
  ...over
});

type Entry = unknown | { status: number; body: unknown };

const isEntry = (value: unknown): value is { status: number; body: unknown } =>
  typeof value === 'object' &&
  value !== null &&
  'status' in value &&
  'body' in value &&
  Object.keys(value).length === 2;

/** Like `mockApi`, but an entry can also be `{ status, body }` to answer an error (a problem's `title` is the code). The first path that starts like the request wins, so list the longer ones first. */
export function stubApi(routes: Record<string, Entry>) {
  const calls: string[] = [];
  vi.stubGlobal(
    'fetch',
    vi.fn(async (input: RequestInfo | URL) => {
      const path = String(input);
      calls.push(path);
      const hit = Object.keys(routes).find((prefix) => path.startsWith(prefix));
      const entry = hit ? routes[hit] : undefined;
      const status = hit ? (isEntry(entry) ? entry.status : 200) : 404;
      const body = hit ? (isEntry(entry) ? entry.body : entry) : {};
      return new Response(JSON.stringify(body), { status, headers: { 'content-type': 'application/json' } });
    })
  );
  return calls;
}
