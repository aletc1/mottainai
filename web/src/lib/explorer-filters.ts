import { isIndustry, isRegion, isSector } from '@/lib/focus-scope';

/** The filters that narrow the explorer to stocks. They live in the address (`noAlerts=1`, `region=Europe`…) so a link keeps them. */
export interface ExplorerFilterValues {
  noAlerts: boolean;
  noDebtAlerts: boolean;
  inFocus: boolean;
  /** Meets the initial screen (INV-7b): every criterion that applies is met. */
  screen: boolean;
  region?: string;
  sector?: string;
  industry?: string;
}

export const NO_EXPLORER_FILTERS: ExplorerFilterValues = {
  noAlerts: false,
  noDebtAlerts: false,
  inFocus: false,
  screen: false
};

/** What the address says, with anything that is not a key the server knows left out. */
export function readExplorerFilters(params: Pick<URLSearchParams, 'get'>): ExplorerFilterValues {
  const region = params.get('region') ?? undefined;
  const sector = params.get('sector') ?? undefined;
  const industry = params.get('industry') ?? undefined;
  return {
    noAlerts: params.get('noAlerts') === '1',
    noDebtAlerts: params.get('noDebtAlerts') === '1',
    inFocus: params.get('inFocus') === '1',
    screen: params.get('screen') === '1',
    region: isRegion(region) ? region : undefined,
    sector: !industry && isSector(sector) ? sector : undefined,
    industry: isIndustry(industry) ? industry : undefined
  };
}

export function countExplorerFilters(filters: ExplorerFilterValues): number {
  return [
    filters.noAlerts,
    filters.noDebtAlerts,
    filters.inFocus,
    filters.screen,
    filters.region,
    filters.sector,
    filters.industry
  ].filter(Boolean).length;
}

/** The address parameters for a set of filters: what is off is removed. */
export function explorerFilterParams(filters: ExplorerFilterValues): Record<string, string | null> {
  return {
    noAlerts: filters.noAlerts ? '1' : null,
    noDebtAlerts: filters.noDebtAlerts ? '1' : null,
    inFocus: filters.inFocus ? '1' : null,
    screen: filters.screen ? '1' : null,
    region: filters.region ?? null,
    sector: filters.sector ?? null,
    industry: filters.industry ?? null
  };
}

/** Region, sector, industry, "in focus" and the initial screen only exist for stocks, so with one of them on the other types have nothing to show. The two check filters leave what has no checks alone. */
export function narrowsToStocks(filters: ExplorerFilterValues): boolean {
  return (
    filters.inFocus ||
    filters.screen ||
    filters.region !== undefined ||
    filters.sector !== undefined ||
    filters.industry !== undefined
  );
}
