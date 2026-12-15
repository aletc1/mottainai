import { keepPreviousData, useInfiniteQuery, useQueries, useQueryClient } from '@tanstack/react-query';
import { useApiMutation, useGet } from '@/hooks/core';
import { apiRequest } from '@/lib/api';
import type { AssetClass } from '@/lib/market';

export interface InstrumentSummary {
  key: string;
  isin: string | null;
  name: string;
  subtitle: string | null;
  assetClass: AssetClass;
  etpKind: string | null;
  ticker: string | null;
  country: string | null;
  logoUrl: string | null;
  derivatives: string[];
  /** The company's sector and industry (taxonomy keys, named by the dictionaries); null until it is classified. */
  sectorKey?: string | null;
  industryKey?: string | null;
  /** Only in the explorer's answers: the stored quote (never fetched for a list) and the mark of the family's analysis. */
  lastQuote?: {
    price: number;
    changePercent: number | null;
    currency: string;
    source: string;
    fetchedAt: string;
  } | null;
  analysis?: { savedAt: string; outOfDate: boolean } | null;
  /** Stocks only, and only in the explorer's answers: how many of the stock's warning checks are at each level. */
  checks?: CheckSummary | null;
  /** Stocks only, in the explorer's answers: how many of the nine criteria of the initial screen are met, not met, without data or not applicable. */
  screen?: ScreenCounts | null;
  /** Stocks only, in the explorer's answers: the place in this week's global list "En el foco", when it is in it. */
  focus?: { rank: number; runId: string } | null;
}

/** How many of the nine criteria of the initial screen are met, not met, without data or do not apply: they add up to nine. Only counts, never a grade. */
export interface ScreenCounts {
  met: number;
  notMet: number;
  noData: number;
  notApplicable: number;
}

export interface InstrumentPage {
  items: InstrumentSummary[];
  total: number;
  /** `all` and one entry per class; they follow the search text and the derivatives filter, not the type. */
  counts: Record<string, number>;
}

export interface Quote {
  price: number;
  change: number | null;
  /** In percent: 0.4 is 0,4 %. */
  changePercent: number | null;
  dayLow: number | null;
  dayHigh: number | null;
  low52Week: number | null;
  high52Week: number | null;
  previousClose: number | null;
  volume: number | null;
  exchange: string | null;
  currency: string;
  originalCurrency: string;
  marketTime: string | null;
  source: string;
  fetchedAt: string;
  marketOpen: boolean;
}

/** Fractions (0.147 is 14,7 %), in `currency` (the display currency when the rates allowed the conversion). */
export interface RiskMetrics {
  asOfDate: string;
  yearsOfHistory: number;
  annualisedReturn10Y: number | null;
  annualisedReturn5Y: number | null;
  volatility: number | null;
  maxDrawdown: number | null;
  bestYear: number | null;
  bestYearReturn: number | null;
  worstYear: number | null;
  worstYearReturn: number | null;
  totalReturn: number | null;
  worst12Months: number | null;
  returnRiskRatio: number | null;
  positiveMonthsPct: number | null;
  currency: string | null;
  computedAt: string;
}

export interface KeyData {
  sector: string | null;
  industry: string | null;
  country: string | null;
  website: string | null;
  exchange: string | null;
  currency: string | null;
  ticker: string | null;
  isin: string | null;
  sources: string[];
  fetchedAt: string | null;
  sectorKey: string | null;
  industryKey: string | null;
  classificationOrigin: string | null;
}

export interface AnnualYear {
  fiscalYear: number;
  periodEnd: string;
  revenue: number | null;
  operatingIncome: number | null;
  netIncome: number | null;
  freeCashFlow: number | null;
  netDebt: number | null;
  dilutedShares: number | null;
  debtIncludesLeases: boolean;
  /** `sec`, `esef` or `yahoo-fundamentals`. */
  source: string;
  form: string | null;
  filedOn: string | null;
  /** `filed`, `published` or `date-added` (the last is the registry's date, a conservative one). */
  dateBasis: string | null;
  grossProfit: number | null;
  ebitda: number | null;
  epsDiluted: number | null;
  totalAssets: number | null;
  /** Per figure (`ebitda`, `netDebt`…), how it was built: `inferred`, `derived`, `depreciation-only`, `fallback`… */
  flags: Record<string, string[]>;
}

/** Money in `currency` (the accounts' own, or the display currency when `converted`); shares are counts. A null is no data. */
export interface AnnualAccounts {
  currency: string;
  accountsCurrency: string;
  converted: boolean;
  years: AnnualYear[];
  source: string;
  fetchedAt: string;
  /** Any year shown comes from a personal-use source. */
  personalUse: boolean;
}

export interface Dividends {
  distribution: 'distributing' | 'accumulating' | 'unknown';
  annualRate: number | null;
  yield: number | null;
  payoutRatio: number | null;
  nextExDate: string | null;
  trailingTwelveMonths: number | null;
  currency: string | null;
  events: { exDate: string; amount: number; currency: string | null }[];
  source: string | null;
  fetchedAt: string | null;
}

export interface About {
  title: string;
  text: string;
  language: string;
  sourceUrl: string;
  licence: string;
  fetchedAt: string;
}

export interface CatalogueData {
  source: string;
  rawType: string;
  sectorText: string | null;
  country: string | null;
  issuer: string | null;
  indices: string[];
  derivatives: string[];
  fetchedAt: string;
}

export type PageBlock =
  | 'checks'
  | 'funnel'
  | 'chart'
  | 'quote'
  | 'risk'
  | 'simulator'
  | 'dividends'
  | 'keyData'
  | 'annualAccounts'
  | 'about'
  | 'analysis'
  | 'catalogue';
export type Basis = 'TotalReturn' | 'PriceOnly';

export interface InstrumentDetail {
  header: InstrumentSummary;
  isActive: boolean;
  currency: string | null;
  brokerUrl: string | null;
  cannotBeBought: boolean;
  blocks: PageBlock[];
  quote: Quote | null;
  risk: Partial<Record<Basis, RiskMetrics>>;
  keyData: KeyData | null;
  annualAccounts: AnnualAccounts | null;
  dividends: Dividends | null;
  about: About | null;
  catalogue: CatalogueData | null;
  notices: string[];
}

export type Range = '1D' | '1M' | '6M' | '1Y' | '5Y' | 'MAX';

export interface History {
  range: Range;
  basis: Basis;
  currency: string | null;
  originalCurrency: string | null;
  points: { at: string; value: number }[];
  source: string | null;
  fetchedAt: string | null;
  marketOpen: boolean;
  notice: string | null;
}

export interface Simulation {
  basis: Basis;
  years: number;
  currency: string | null;
  originalCurrency: string | null;
  result: {
    startMonth: string;
    months: number;
    contributed: number;
    todayMonthly: number;
    todayLumpSum: number;
    truncated: boolean;
    points: { date: string; contributed: number; monthly: number; lumpSum: number }[];
  };
}

export const PAGE_SIZE = 24;

export interface SearchFilters {
  q: string;
  type: AssetClass | 'all';
  derivatives: boolean;
  /** Narrow the explorer to stocks (INV-8). Each applies before the counts, so the chips still add up. */
  noAlerts?: boolean;
  noDebtAlerts?: boolean;
  region?: string;
  sector?: string;
  industry?: string;
  inFocus?: boolean;
  /** Meets the initial screen (INV-7b). */
  screen?: boolean;
}

function searchPath(filters: SearchFilters, page: number, size: number) {
  const params = new URLSearchParams({ page: String(page), size: String(size) });
  if (filters.q) params.set('q', filters.q);
  if (filters.type !== 'all') params.set('type', filters.type);
  if (filters.derivatives) params.set('derivatives', 'true');
  if (filters.noAlerts) params.set('noAlerts', 'true');
  if (filters.noDebtAlerts) params.set('noDebtAlerts', 'true');
  if (filters.region) params.set('region', filters.region);
  if (filters.sector) params.set('sector', filters.sector);
  if (filters.industry) params.set('industry', filters.industry);
  if (filters.inFocus) params.set('inFocus', 'true');
  if (filters.screen) params.set('screen', 'met');
  return `/api/market/instruments?${params}`;
}

/** The explorer's list, a page at a time. The counts of the first page are the chips. */
export function useInstrumentList(filters: SearchFilters, enabled = true) {
  return useInfiniteQuery<InstrumentPage, Error>({
    queryKey: ['market', 'list', filters],
    queryFn: ({ pageParam, signal }) =>
      apiRequest<InstrumentPage>('GET', searchPath(filters, pageParam as number, PAGE_SIZE), { signal }),
    initialPageParam: 1,
    getNextPageParam: (last, pages) => (pages.length * PAGE_SIZE < last.total ? pages.length + 1 : undefined),
    placeholderData: keepPreviousData,
    enabled
  });
}

/** The first few of each type, for the "by type" view. */
export function useInstrumentSections(
  types: AssetClass[],
  filters: Omit<SearchFilters, 'type'>,
  size: number,
  enabled: boolean
) {
  return useQueries({
    queries: types.map((type) => ({
      queryKey: ['market', 'section', type, filters, size],
      queryFn: ({ signal }: { signal: AbortSignal }) =>
        apiRequest<InstrumentPage>('GET', searchPath({ ...filters, type }, 1, size), { signal }),
      enabled
    }))
  });
}

export function useInstrument(key: string | undefined, currency: string, enabled: boolean) {
  return useGet<InstrumentDetail>(
    ['market', 'instrument', key, currency],
    `/api/market/instruments/${encodeURIComponent(key ?? '')}?currency=${currency}`,
    { enabled }
  );
}

export function useHistory(key: string, range: Range, basis: Basis, currency: string, open: boolean) {
  const path = `/api/market/instruments/${encodeURIComponent(key)}/history?range=${range}&basis=${basis}&currency=${currency}`;
  return useQueries({
    queries: [
      {
        queryKey: ['market', 'history', key, range, basis, currency],
        queryFn: ({ signal }: { signal: AbortSignal }) => apiRequest<History>('GET', path, { signal }),
        placeholderData: keepPreviousData,
        // The intraday chart follows the market only while it is open; a hidden tab is never polled (the default).
        refetchInterval: range === '1D' && open ? 60_000 : false
      }
    ]
  })[0];
}

export function useSimulation(
  key: string,
  initial: number,
  monthly: number,
  years: number,
  basis: Basis,
  currency: string,
  enabled = true
) {
  const path = `/api/market/instruments/${encodeURIComponent(key)}/simulation?initial=${initial}&monthly=${monthly}&years=${years}&basis=${basis}&currency=${currency}`;
  return useQueries({
    queries: [
      {
        queryKey: ['market', 'simulation', key, initial, monthly, years, basis, currency],
        queryFn: ({ signal }: { signal: AbortSignal }) => apiRequest<Simulation>('GET', path, { signal }),
        placeholderData: keepPreviousData,
        retry: false,
        enabled
      }
    ]
  })[0];
}

/** What a mark says about a question of the checklist: the sources show signs of it, show a concern, or do not settle it. It describes what was read, never the asset. */
export type AnalysisMark = 'evidence' | 'concern' | 'unclear';

/** The text sections of an analysis. The last five (schema version 2) answer questions of the long-term checklist and may each carry a mark in `<name>Mark`. */
export type AnalysisTextSection =
  | 'summary'
  | 'performanceAndRisk'
  | 'income'
  | 'whatToWatch'
  | 'openQuestions'
  | 'businessModel'
  | 'moat'
  | 'growthRunway'
  | 'capitalAllocation'
  | 'risks';

export type AnalysisSection =
  AnalysisTextSection | `${'businessModel' | 'moat' | 'growthRunway' | 'capitalAllocation' | 'risks'}Mark`;

/** What the app stamped when the analysis was saved (never written by Claude): the dates of the data it saw. */
export interface AnalysisContext {
  assetClass?: string;
  quote?: { source: string; fetchedAt: string; marketTime: string | null } | null;
  history?: { from: string; to: string; source: string | null } | null;
}

export interface SavedAnalysis {
  version: number;
  schemaVersion: number;
  language: string;
  sections: Partial<Record<AnalysisSection, string>>;
  context: AnalysisContext;
  assetClass: string;
  savedBy: string | null;
  client: string | null;
  origin: string;
  createdAt: string;
  outOfDate: boolean;
  outOfDateReason: 'age' | 'class-changed' | null;
}

export interface AnalysisVersion {
  version: number;
  createdAt: string;
  savedBy: string | null;
  client: string | null;
  outOfDate: boolean;
}

export interface InstrumentAnalysis {
  key: string;
  analysis: SavedAnalysis | null;
  versions: AnalysisVersion[];
}

/** The family's saved analysis of an asset: the latest, or one version. Only Claude, over MCP, writes one. */
export function useInstrumentAnalysis(key: string, version: number | null, enabled = true) {
  const suffix = version === null ? '' : `?version=${version}`;
  return useGet<InstrumentAnalysis>(
    ['market', 'analysis', key, version],
    `/api/market/instruments/${encodeURIComponent(key)}/analysis${suffix}`,
    { enabled }
  );
}

/** Adds a stock or ETF the catalogue does not list, by its ISIN, and answers with the instrument (its `key` is the address of its page). */
export function useLookupInstrument() {
  const queryClient = useQueryClient();
  return useApiMutation(
    (isin: string) => apiRequest<InstrumentSummary>('POST', '/api/market/instruments/lookup', { body: { isin } }),
    async () => {
      await queryClient.invalidateQueries({ queryKey: ['market'] });
    }
  );
}

export function useDeleteInstrumentAnalysis(key: string) {
  const queryClient = useQueryClient();
  return useApiMutation(
    (version: number) =>
      apiRequest<void>('DELETE', `/api/market/instruments/${encodeURIComponent(key)}/analysis/${version}`),
    async () => {
      // The explorer's marks come from the same data.
      await queryClient.invalidateQueries({ queryKey: ['market'] });
    }
  );
}

/** The levels of a warning check. `NoData` is "Sin datos" and is never good news; `NotApplicable` is a check that does not apply to this company. */
export type CheckLevel = 'Ok' | 'Warn' | 'Alert' | 'Info' | 'NoData' | 'NotApplicable';
export type CheckQuestion = 'expensive' | 'business' | 'growth' | 'debt' | 'risk' | 'data';

/** One check: the facts a sentence is made of (figures with the thresholds that applied, dates, sources, notes). The page writes the sentence. */
export interface CheckLine {
  key: string;
  question: CheckQuestion;
  level: CheckLevel;
  reason: string | null;
  figures: Record<string, number>;
  labels: Record<string, string>;
  notes: string[];
}

/** A line of "Before you place an order", computed live from the market's hours. */
export interface OrderLine {
  key: string;
  level: CheckLevel;
  figures: Record<string, number>;
  labels: Record<string, string>;
}

export interface CheckCounts {
  alerts: number;
  warnings: number;
  ok: number;
  info: number;
  noData: number;
}

export interface CheckSummary {
  total: CheckCounts;
  perQuestion: Record<CheckQuestion, CheckCounts>;
}

/** What one criterion of the initial screen says. A criterion without data is never met; one that does not apply (banks and insurers on cash flow, debt and margins) is counted apart. */
export type ScreenOutcome = 'Met' | 'NotMet' | 'NoData' | 'NotApplicable';

export interface ScreenLine {
  key: string;
  outcome: ScreenOutcome;
  reason: string | null;
  /** Numbers, the threshold that applied among them. */
  figures: Record<string, number>;
  /** Dates and bases (`firstYear`, `lastYear`, `year`, `taxBasis`). */
  labels: Record<string, string>;
}

/** The initial screen of a stock (INV-7b): nine criteria and their counts. Information about the stock, never an alert or a grade. */
export interface InitialScreen {
  counts: ScreenCounts;
  lines: ScreenLine[];
  computedAt: string;
}

export interface InstrumentChecks {
  key: string;
  name: string;
  checks: CheckLine[];
  summary: CheckSummary;
  beforeOrder: OrderLine[];
  market: string | null;
  computedAt: string | null;
  paramsVersion: number | null;
  funnelRun: string | null;
  funnelAsOf: string | null;
  reference: { rate: number; label: string; asOf: string } | null;
  /** Null until the first run (or an on-demand recompute) has computed it. */
  screen?: InitialScreen | null;
}

/** The warning checks of a stock, from their own endpoint so the page does not wait for them. */
export function useInstrumentChecks(key: string | undefined, enabled: boolean) {
  return useGet<InstrumentChecks>(
    ['market', 'checks', key],
    `/api/market/instruments/${encodeURIComponent(key ?? '')}/checks`,
    { enabled }
  );
}
