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

const root = ['admin', 'market'] as const;

export function useMarketStatus() {
  return useGet<MarketStatus>([...root, 'status'], '/api/admin/market/status');
}

export function useMarketRuns() {
  return useGet<MarketRun[]>([...root, 'runs'], '/api/admin/market/runs');
}

export function useMarketIssues() {
  return useGet<MarketIssue[]>([...root, 'issues'], '/api/admin/market/issues');
}

export function useQueueMarketRun() {
  const queryClient = useQueryClient();
  return useApiMutation(
    (variables: { kind: string; scope?: string }) =>
      apiRequest<void>('POST', '/api/admin/market/runs', { body: variables }),
    () => queryClient.invalidateQueries({ queryKey: [...root, 'runs'] })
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
