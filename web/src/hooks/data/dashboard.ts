import { useGet } from '@/hooks/core';

/** One currency's cash flow for a period. Everything is positive in its own direction: spending is money out. */
export interface Cashflow {
  income: number;
  spending: number;
  toSavings: number;
  net: number;
  /** Net over income; null when nothing came in. */
  savingsRate: number | null;
  uncategorisedSpending: number;
  count: number;
}

export interface Comparison {
  from: string;
  to: string;
  /** The history starts inside it, so it is a lower bound. */
  partial: boolean;
  value: Cashflow;
}

export interface Average {
  monthsUsed: number;
  value: Cashflow;
}

export interface SeriesPoint {
  /** `yyyy-mm` */
  month: string;
  income: number;
  spending: number;
  net: number;
  partial: boolean;
}

export interface TopCategory {
  nodeId: string | null;
  name: string;
  color: string | null;
  spending: number;
  average: number | null;
  count: number;
}

export interface NatureSplit {
  fixed: number;
  essential: number;
  discretionary: number;
  unassigned: number;
}

export interface Pending {
  count: number;
  net: number;
}

export interface CurrencyOverview {
  currency: string;
  period: Cashflow;
  lastYear: Comparison | null;
  average: Average | null;
  series: SeriesPoint[];
  topCategories: TopCategory[];
  nature: NatureSplit;
  pending: Pending;
}

export interface DashboardOverview {
  from: string;
  to: string;
  inProgress: boolean;
  historyStart: string | null;
  currencies: CurrencyOverview[];
}

export interface BreakdownNode {
  id: string | null;
  parentId: string | null;
  name: string;
  color: string | null;
  /** `Expense`, `Income`, `Saving`, `Refund` or `Uncategorised`. */
  kind: string;
  nature: 'Fixed' | 'Essential' | 'Discretionary' | null;
  /** The signed total of the node and everything below it (credits positive). */
  net: number;
  ownNet: number;
  count: number;
  ownCount: number;
  credits: number;
  debits: number;
}

export interface CurrencyBreakdown {
  currency: string;
  totals: Cashflow;
  nature: NatureSplit;
  pending: Pending;
  nodes: BreakdownNode[];
}

export interface CategoryBreakdown {
  from: string;
  to: string;
  currencies: CurrencyBreakdown[];
}

/** `api` is the query string from `useDashboardFilters().api`: the period and the holder. */
export function useDashboardOverview(api: string, enabled = true) {
  return useGet<DashboardOverview>(['dashboard', 'overview', api], `/api/dashboard/overview?${api}`, { enabled });
}

export function useCategoryBreakdown(api: string, enabled = true) {
  return useGet<CategoryBreakdown>(['dashboard', 'categories', api], `/api/dashboard/categories?${api}`, { enabled });
}
