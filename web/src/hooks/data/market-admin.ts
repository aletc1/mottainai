import { useQueryClient } from '@tanstack/react-query';
import { useApiMutation, useGet } from '@/hooks/core';
import { apiRequest } from '@/lib/api';

export interface MarketSourceStatus {
  source: string;
  lastSuccessAt: string | null;
  lastFailureAt: string | null;
  lastErrorCode: string | null;
  consecutiveFailures: number;
}

/** How far the fundamentals reach in one home region (empty region: home market not known yet). `withFourYears` is per source. */
export interface FundamentalsCoverage {
  region: string;
  stocks: number;
  withSymbol: number;
  withCap: number;
  inUniverse: number;
  withoutSector: number;
  withFourYears: Record<string, number>;
}

export interface MarketStatus {
  sources: MarketSourceStatus[];
  classCounts: Record<string, number>;
  personalUseSources: boolean;
  issueCount: number;
  coverage: FundamentalsCoverage[];
}

/** Official accounts (INV-5) per source and region; `latestYearFigures` is how many companies have each figure in their latest year. */
export interface OfficialCoverageRow {
  source: string;
  region: string;
  companies: number;
  linked: number;
  pendingIfrs: number;
  fourYears: number;
  fiveYears: number;
  tenYears: number;
  latestYearFigures: Record<string, number>;
}

export interface UnlinkedCompany {
  source: string;
  region: string;
  name: string;
  identifier: string;
  sizeBasis: string | null;
  sizeEur: number | null;
}

export interface OfficialSourceProgress {
  source: string;
  bulkReadAt: string | null;
  bulkInProgress: boolean;
  indexThrough: string | null;
  /** The European register: the newest day a report was added that the index walk has taken. */
  indexCursorAt: string | null;
}

/** European stocks of one country and how far the official accounts reach them; `notOnRegister` is Germany and Switzerland, on Yahoo until ESAP. */
export interface CountryCoverage {
  country: string;
  stocks: number;
  linked: number;
  withOfficialYears: number;
  withFourOfficialYears: number;
  yahooOnly: number;
  notOnRegister: boolean;
}

/** Yahoo against the official figures: `relative` and `tolerance` are fractions. */
export interface SourceComparison {
  tolerance: number;
  figures: { figure: string; pairs: number; within: number }[];
  worst: { instrumentKey: string; fiscalYear: number; figure: string; relative: number }[];
}

export interface OfficialCoverage {
  rows: OfficialCoverageRow[];
  unlinked: UnlinkedCompany[];
  progress: OfficialSourceProgress[];
  comparison: SourceComparison;
  countries: CountryCoverage[];
}

export interface MarketRun {
  id: string;
  kind: string;
  scope: string;
  windowAt: string | null;
  trigger: string;
  status: string;
  createdAt: string;
  startedAt: string | null;
  finishedAt: string | null;
  attempt: number;
  total: number;
  ok: number;
  failed: number;
  skipped: number;
  errorCode: string | null;
}

export interface MarketIssue {
  key: string;
  isin: string | null;
  name: string;
  assetClass: string;
  reason: 'unclassified' | 'no-symbol';
  rawType: string | null;
}

export interface FunnelAdminRun {
  id: string;
  asOf: string;
  paramsVersion: number;
  evaluated: number;
  scored: number;
  durationMs: number;
}

export interface FunnelRegionAsOf {
  oldest: string;
  newest: string;
}

export interface FunnelTopItem {
  rank: number;
  key: string;
  name: string;
  score: number;
}

/** One run of the weekly funnel for the administrator: parameters, counts per stage and region, what was dropped and why. */
export interface FunnelAdminDetail {
  id: string;
  asOf: string;
  paramsVersion: number;
  paramsHash: string;
  paramsChanged: boolean;
  parameters: Record<string, unknown>;
  fundamentalsAsOf: Record<string, FunnelRegionAsOf>;
  pricesAsOf: Record<string, FunnelRegionAsOf>;
  counts: { stages: Record<string, Record<string, number>>; dropped: Record<string, Record<string, number>> };
  top: { region: string; items: FunnelTopItem[] }[];
}

export interface FunnelAdmin {
  runs: FunnelAdminRun[];
  detail: FunnelAdminDetail | null;
}

const root = ['admin', 'market'] as const;

export function useMarketStatus() {
  return useGet<MarketStatus>([...root, 'status'], '/api/admin/market/status');
}

export function useOfficialCoverage() {
  return useGet<OfficialCoverage>([...root, 'official'], '/api/admin/market/official');
}

export function useMarketRuns() {
  return useGet<MarketRun[]>([...root, 'runs'], '/api/admin/market/runs');
}

export function useFunnelAdmin(run?: string) {
  return useGet<FunnelAdmin>(
    [...root, 'funnel', run ?? 'latest'],
    `/api/admin/market/funnel${run ? `?run=${encodeURIComponent(run)}` : ''}`
  );
}

export function useMarketIssues() {
  return useGet<MarketIssue[]>([...root, 'issues'], '/api/admin/market/issues');
}

export function useQueueMarketRun() {
  const queryClient = useQueryClient();
  return useApiMutation(
    (variables: { kind: string; scope?: string }) =>
      apiRequest<void>('POST', '/api/admin/market/runs', { body: variables }),
    async () => {
      await queryClient.invalidateQueries({ queryKey: [...root, 'runs'] });
      await queryClient.invalidateQueries({ queryKey: [...root, 'funnel'] });
      await queryClient.invalidateQueries({ queryKey: [...root, 'checks'] });
    }
  );
}

export function useSetInstrumentClass() {
  const queryClient = useQueryClient();
  return useApiMutation(
    ({ key, assetClass }: { key: string; assetClass: string }) =>
      apiRequest<void>('PUT', `/api/admin/market/instruments/${encodeURIComponent(key)}/asset-class`, {
        body: { assetClass }
      }),
    async () => {
      await queryClient.invalidateQueries({ queryKey: root });
      await queryClient.invalidateQueries({ queryKey: ['market'] });
    }
  );
}

export function useSetInstrumentSymbol() {
  const queryClient = useQueryClient();
  return useApiMutation(
    ({ key, symbol }: { key: string; symbol: string }) =>
      apiRequest<void>('PUT', `/api/admin/market/instruments/${encodeURIComponent(key)}/symbol`, { body: { symbol } }),
    async () => {
      await queryClient.invalidateQueries({ queryKey: root });
      await queryClient.invalidateQueries({ queryKey: ['market'] });
    }
  );
}

const refreshMarket = async (queryClient: ReturnType<typeof useQueryClient>) => {
  await queryClient.invalidateQueries({ queryKey: root });
  await queryClient.invalidateQueries({ queryKey: ['market'] });
};

export function useSetInstrumentClassification() {
  const queryClient = useQueryClient();
  return useApiMutation(
    ({ key, sectorKey, industryKey }: { key: string; sectorKey: string; industryKey?: string | null }) =>
      apiRequest<void>('PUT', `/api/admin/market/instruments/${encodeURIComponent(key)}/classification`, {
        body: { sectorKey, industryKey }
      }),
    () => refreshMarket(queryClient)
  );
}

export function useClearInstrumentClassification() {
  const queryClient = useQueryClient();
  return useApiMutation(
    ({ key }: { key: string }) =>
      apiRequest<void>('DELETE', `/api/admin/market/instruments/${encodeURIComponent(key)}/classification`),
    () => refreshMarket(queryClient)
  );
}

/** A LEI by hand, or `sameAsKey` (copies that instrument's LEI); neither hands the stock back to GLEIF. */
export function useSetInstrumentIssuer() {
  const queryClient = useQueryClient();
  return useApiMutation(
    ({ key, lei, sameAsKey }: { key: string; lei?: string | null; sameAsKey?: string | null }) =>
      apiRequest<void>('PUT', `/api/admin/market/instruments/${encodeURIComponent(key)}/issuer`, {
        body: { lei, sameAsKey }
      }),
    () => refreshMarket(queryClient)
  );
}

export interface CheckReferenceRate {
  rate: number;
  label: string;
  asOf: string;
}

export interface ChecksAdmin {
  parameters: Record<string, number>;
  paramsHash: string;
  paramsVersion: number | null;
  paramsChanged: boolean;
  reference: CheckReferenceRate | null;
  previousReferences: CheckReferenceRate[];
  runs: {
    id: string;
    asOf: string;
    paramsVersion: number;
    evaluated: number;
    changed: number;
    durationMs: number;
    funnelRun: string | null;
  }[];
  counts: { check: string; region: string | null; level: string; count: number }[];
  noDataReasons: { check: string; reason: string; count: number }[];
  mostAffected: { key: string; name: string; region: string | null; noDataChecks: number; checks: string[] }[];
}

export function useChecksAdmin() {
  return useGet<ChecksAdmin>([...root, 'checks'], '/api/admin/market/checks');
}

export function useSetCheckReference() {
  const queryClient = useQueryClient();
  return useApiMutation(
    (variables: { rate: number; label: string; asOf: string }) =>
      apiRequest<void>('PUT', '/api/admin/market/checks/reference', { body: variables }),
    async () => {
      await queryClient.invalidateQueries({ queryKey: [...root, 'checks'] });
    }
  );
}
