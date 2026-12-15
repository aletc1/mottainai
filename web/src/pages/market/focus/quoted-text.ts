import type { FunnelQuotedParameters } from '@/hooks/data/market-focus';

/** The numbers of a run's parameters as the sentences quote them: already written out, so the dictionaries only place them. */
export interface QuotedText {
  /** The smallest market value, in millions of euros (`300 M €`). */
  cap: string;
  /** Net debt over EBITDA, as the ratio (`3`). */
  debt: string;
  /** The largest yearly growth of the share count (`2 %`). */
  growth: string;
  shareYears: number;
  fcfWindow: number;
  months: number;
  priceDays: number;
  minYears: number;
  perSector: number;
  focusSize: number;
  discount: string;
  valuationYears: number;
  minEpsYears: number;
  minPeers: number;
}

const number = new Intl.NumberFormat('es-ES', { maximumFractionDigits: 2, useGrouping: 'always' });
const percent = new Intl.NumberFormat('es-ES', { style: 'percent', maximumFractionDigits: 1 });

export function quotedText(p: FunnelQuotedParameters): QuotedText {
  return {
    cap: `${number.format(p.minMarketCapEur / 1_000_000)} M €`,
    debt: number.format(p.maxNetDebtToEbitda),
    growth: percent.format(p.maxShareGrowth).replace(/\s/g, ' '),
    shareYears: p.shareGrowthYears,
    fcfWindow: p.fcfWindow,
    months: p.maxAccountsAgeMonths,
    priceDays: p.maxPriceAgeDays,
    minYears: p.minYears,
    perSector: p.maxPerSectorGlobal,
    focusSize: p.focusSize,
    discount: percent.format(p.discountRate).replace(/\s/g, ' '),
    valuationYears: p.valuationYears,
    minEpsYears: p.minEpsYears,
    minPeers: p.minPeers
  };
}
