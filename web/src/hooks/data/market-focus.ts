import { ApiError, useGet } from '@/hooks/core';
import type { CheckSummary, InstrumentSummary } from '@/hooks/data/market';

/** What a run says about itself: when it is from and the version of the parameters it ran with (a new one whenever they changed). */
export interface FunnelRunInfo {
  id: string;
  asOf: string;
  paramsVersion: number;
  paramsHash: string;
}

export interface RegionAsOf {
  oldest: string;
  newest: string;
}

/** The numbers of the run's parameters that a sentence quotes: the text follows the run it explains, never a number copied into the page. */
export interface FunnelQuotedParameters {
  minMarketCapEur: number;
  minYears: number;
  maxPriceAgeDays: number;
  maxAccountsAgeMonths: number;
  fcfWindow: number;
  fcfPositiveYears: number;
  maxNetDebtToEbitda: number;
  /** A fraction: 0.02 is 2 % a year. */
  maxShareGrowth: number;
  shareGrowthYears: number;
  minPeers: number;
  focusSize: number;
  maxPerSectorGlobal: number;
  discountRate: number;
  valuationYears: number;
  minEpsYears: number;
}

export interface FunnelRunData {
  fundamentalsAsOf: Record<string, RegionAsOf>;
  pricesAsOf: Record<string, RegionAsOf>;
  /** The regions the run ranks: the page never assumes which. */
  rankedRegions: string[];
  parameters: FunnelQuotedParameters;
}

export interface FocusStanding {
  inFocus: boolean;
  since: string | null;
  consecutiveRuns: number;
  timesEntered: number;
}

export type FocusChange = 'Entered' | 'Exited' | 'Moved';
export type FocusReason = 'Score' | 'Filter' | 'Data' | 'Params';

export interface FocusMovement {
  key: string;
  name: string;
  change: FocusChange;
  previousRank: number | null;
  newRank: number | null;
  /** The stage the company stopped at when it left (5 is scored). */
  newStage: number | null;
  reason: FocusReason;
  /** A rule code, `sector-cap`, `left-scope`, `not-evaluated`; with the reason `Params` it is `reason:detail` or just `reason`. */
  detail: string | null;
}

export type ValuationPosition = 'belowPessimistic' | 'withinRange' | 'aboveOptimistic';

export interface FocusRange {
  pessimistic: number;
  base: number;
  optimistic: number;
  /** Today's price in the accounts' currency (the range's own), so the bar never mixes two currencies. */
  price: number | null;
  currency: string;
}

export interface FocusItem {
  rank: number;
  globalRank: number;
  key: string;
  name: string;
  isin: string | null;
  ticker: string | null;
  logoUrl: string | null;
  region: string | null;
  country: string | null;
  sectorKey: string | null;
  industryKey: string | null;
  /** 0 to 100: the mean of the quality and price percentiles. A rank from fixed rules, not a judgement. */
  score: number;
  qualityPct: number;
  pricePct: number;
  valuationPosition: ValuationPosition | null;
  /** A fraction per year. */
  impliedReturn: number | null;
  valuationCurrency: string | null;
  range: FocusRange | null;
  priceAt: string | null;
  movement: FocusMovement | null;
  global: FocusStanding;
  inRegion: FocusStanding | null;
  checks: CheckSummary | null;
  /** The family's own mark; never stored on the device. */
  analysis: { savedAt: string; outOfDate: boolean } | null;
}

export interface FocusList {
  run: FunnelRunInfo;
  data: FunnelRunData;
  scope: string;
  size: number;
  maxPerSector: number;
  ranked: number;
  items: FocusItem[];
  hiddenByFilter: number;
}

export interface FocusChanges {
  run: FunnelRunInfo;
  previous: FunnelRunInfo | null;
  scope: string;
  movements: FocusMovement[];
}

export interface FunnelRunSummary {
  id: string;
  asOf: string;
  paramsVersion: number;
  evaluated: number;
  scored: number;
}

export type AttemptStatus = 'Queued' | 'Running' | 'Succeeded' | 'Failed';

export interface FunnelRuns {
  runs: FunnelRunSummary[];
  /** The latest attempt to run the screen, which may have failed and published nothing. */
  lastAttempt: { status: AttemptStatus; at: string } | null;
  /** The indexes that have members: empty until something writes them, and then the page hides the index scope. */
  indexKeys: string[];
}

/** A 4xx with a code is the server's settled answer (no run yet, not evaluated, region not ranked): asking again only makes the page wait, and an invalidation of the market's queries wait with it. */
const retryUnlessAnswered = (failures: number, error: Error) =>
  failures < 1 && !(error instanceof ApiError && error.status >= 400 && error.status < 500);

export interface FocusFilters {
  noAlerts: boolean;
  noDebtAlerts: boolean;
}

function focusPath(scope: string, run: string | null, filters?: FocusFilters) {
  const params = new URLSearchParams({ scope });
  if (run) params.set('run', run);
  if (filters?.noAlerts) params.set('noAlerts', 'true');
  if (filters?.noDebtAlerts) params.set('noDebtAlerts', 'true');
  return `/api/market/focus?${params}`;
}

/** A list of the focus: one request per list, whatever its scope. The scope and the run must already be validated (`parseScope`, `isGuid`). */
export function useFocusList(scope: string, run: string | null, filters: FocusFilters, enabled = true) {
  return useGet<FocusList>(
    ['market', 'focus', scope, run, filters.noAlerts, filters.noDebtAlerts],
    focusPath(scope, run, filters),
    {
      enabled,
      retry: retryUnlessAnswered,
      // The same list with the other filter on keeps what is on screen while it loads.
      keep: (key) => key[1] === 'focus' && key[2] === scope && key[3] === run
    }
  );
}

export function useFocusChanges(scope: string, run: string | null, enabled = true) {
  const params = new URLSearchParams({ scope });
  if (run) params.set('run', run);
  return useGet<FocusChanges>(['market', 'focus-changes', scope, run], `/api/market/focus/changes?${params}`, {
    enabled,
    retry: retryUnlessAnswered
  });
}

export function useFunnelRuns() {
  return useGet<FunnelRuns>(['market', 'funnel-runs'], '/api/market/runs');
}

export interface ValuationScenario {
  growth: number;
  exitPe: number;
  epsAtEnd: number;
  value: number;
}

export interface ValuationRange {
  /** Why there is no range: `no-eps`, `negative-eps`, `few-eps-years`, `growth-unmeasurable`, `no-price`, `no-exit-pe`. */
  reason: string | null;
  currency: string;
  eps: number | null;
  epsBasis: string | null;
  epsYears: number | null;
  /** Where the exit price-to-earnings came from: the company's own history or its sector. */
  peSource: 'own' | 'sector' | null;
  pessimistic: ValuationScenario | null;
  base: ValuationScenario | null;
  optimistic: ValuationScenario | null;
  price: number | null;
  priceReturn: number | null;
  impliedReturn: number | null;
  dividendYield: number | null;
  position: ValuationPosition | null;
}

export interface MetricFigure {
  value: number | null;
  fiscalYear: number | null;
  currency: string | null;
  source: string | null;
  fetchedAt: string | null;
  /** How the figure was obtained when it was not the reported one (`operating-cash-flow-minus-capex`, `operating-income-plus-depreciation`…). */
  basis: string | null;
}

export interface FunnelMetrics {
  figures: Record<string, MetricFigure>;
  fcfByYear: { fiscalYear: number; value: number | null }[];
  fcfRule: string | null;
  marketCap: number | null;
  marketCapCurrency: string | null;
  marketCapAt: string | null;
  price: number | null;
  priceCurrency: string | null;
  priceAt: string | null;
  accountsCurrency: string;
}

export interface FunnelRatios {
  quality: number | null;
  fcfYield: number | null;
  evEbitda: number | null;
  netDebtEbitda: number | null;
  shareGrowth: number | null;
  pe: number | null;
  fcfCv: number | null;
  qualityPct: number | null;
  fcfYieldPct: number | null;
  evEbitdaPct: number | null;
  pricePct: number | null;
  score: number | null;
  /** `sector`, or `all` when the sector had too few peers and the company was compared with every company. */
  peerLevel: 'sector' | 'all' | null;
}

export interface FunnelStep {
  asOf: string;
  stage: number;
  reason: 'Data' | 'Filter' | null;
  failedRule: string | null;
  globalRank: number | null;
}

export interface InstrumentFunnel {
  run: FunnelRunInfo;
  data: FunnelRunData;
  key: string;
  name: string;
  region: string | null;
  country: string | null;
  sectorKey: string | null;
  industryKey: string | null;
  classificationOrigin: string | null;
  stage: number;
  reason: 'Data' | 'Filter' | null;
  failedRule: string | null;
  failedValue: string | null;
  ratios: FunnelRatios;
  globalRank: number | null;
  valuation: ValuationRange | null;
  metrics: FunnelMetrics | null;
  global: FocusStanding | null;
  inRegion: FocusStanding | null;
  /** Newest first, up to 12 runs. */
  history: FunnelStep[];
}

/** Where a stock stands in this week's screen, from its own endpoint so the page does not wait for it. */
export function useInstrumentFunnel(key: string | undefined, enabled: boolean) {
  return useGet<InstrumentFunnel>(
    ['market', 'funnel', key],
    `/api/market/instruments/${encodeURIComponent(key ?? '')}/funnel`,
    { enabled, retry: retryUnlessAnswered }
  );
}

export type { InstrumentSummary };
