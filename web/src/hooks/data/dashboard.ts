import { useQueryClient } from '@tanstack/react-query';
import { useApiMutation, useGet } from '@/hooks/core';
import type { AmountTotal } from '@/hooks/data/classification';
import { apiRequest } from '@/lib/api';
import type { NatureKey } from '@/lib/nature';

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
  /** While the period runs: the same typical period scaled to the days gone by, to read the to-date figures against. */
  toDate: Cashflow | null;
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
  /** While the period runs: the usual scaled to the days gone by. */
  averageToDate: number | null;
  count: number;
}

export interface TopIncome {
  nodeId: string | null;
  name: string;
  color: string | null;
  income: number;
  average: number | null;
  averageToDate: number | null;
  count: number;
}

export interface NatureSplit {
  fixed: number;
  essential: number;
  discretionary: number;
  variable: number;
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
  topIncome: TopIncome[];
  nature: NatureSplit;
  pending: Pending;
}

/** How far back an account's imported history reaches. The name fields are those of the accounts page (label them with `accountLabel`). */
export interface AccountCoverage {
  accountId: string;
  displayName: string | null;
  name: string | null;
  product: string | null;
  ibanMasked: string | null;
  first: string | null;
  last: string | null;
}

export interface DashboardOverview {
  from: string;
  to: string;
  inProgress: boolean;
  historyStart: string | null;
  currencies: CurrencyOverview[];
  coverage: AccountCoverage[];
}

export interface BreakdownNode {
  id: string | null;
  parentId: string | null;
  name: string;
  color: string | null;
  /** `Expense`, `Income`, `Saving`, `Refund` or `Uncategorised`. */
  kind: string;
  nature: 'Fixed' | 'Essential' | 'Discretionary' | 'Variable' | null;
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

/** One step of "where did the money go": signed (money in positive), so the lines add up to the change in cash. Saving and Transfer lines carry their node. */
export interface MoneyFlowLine {
  kind: 'Income' | 'Spending' | 'Net' | 'Saving' | 'Transfer' | 'OwnAccounts' | 'Change';
  nodeId: string | null;
  name: string | null;
  amount: number;
  count: number;
}

export interface CurrencyMoneyFlow {
  currency: string;
  lines: MoneyFlowLine[];
  pending: Pending;
}

export interface MoneyFlow {
  from: string;
  to: string;
  currencies: CurrencyMoneyFlow[];
}

export interface BiggestMovement {
  id: string;
  bookingDate: string;
  /** Signed; in a person's view, their share of it. */
  amount: number;
  /** Text from the bank or from whoever sent the payment: shown as text, never as markup. */
  counterpartyName: string | null;
  description: string | null;
  categoryId: string | null;
  categoryName: string | null;
  categoryKind: 'Expense' | 'Income' | 'Transfer' | 'Saving' | 'Refund' | 'Uncategorised';
  tags: string[];
}

export interface CurrencyBiggestMovements {
  currency: string;
  items: BiggestMovement[];
}

export interface BiggestMovements {
  from: string;
  to: string;
  currencies: CurrencyBiggestMovements[];
}

/** `api` is the query string from `useDashboardFilters().api`: the period and the holder. */
export function useDashboardOverview(api: string, enabled = true) {
  return useGet<DashboardOverview>(['dashboard', 'overview', api], `/api/dashboard/overview?${api}`, { enabled });
}

/** With `nature` only the spending of that part of the split is rolled into the nodes; `totals` and `nature` stay those of the whole period. */
export function useCategoryBreakdown(api: string, enabled = true, nature: NatureKey | '' = '') {
  const query = nature ? `${api}&nature=${nature}` : api;
  return useGet<CategoryBreakdown>(['dashboard', 'categories', query], `/api/dashboard/categories?${query}`, {
    enabled,
    // Ticking a part of the nature split narrows this same page: the card and the bars stay while the new figures load.
    keep: (previous) => typeof previous[2] === 'string' && previous[2].startsWith(api)
  });
}

export function useMoneyFlow(api: string, enabled = true) {
  return useGet<MoneyFlow>(['dashboard', 'flow', api], `/api/dashboard/flow?${api}`, { enabled });
}

export function useBiggestMovements(api: string, enabled = true) {
  return useGet<BiggestMovements>(['dashboard', 'biggest', api], `/api/dashboard/biggest?${api}`, { enabled });
}

export type CardSign = 'net' | 'debit' | 'credit';

/** A row of a custom card: a saved filter (a category and/or a tag, each with its subtree) and what it adds up to, per currency. */
export interface CardRow {
  id: string;
  label: string;
  categoryId: string | null;
  categoryPath: string | null;
  tagId: string | null;
  tagPath: string | null;
  sign: CardSign;
  totals: AmountTotal[];
  /** The same filter over the whole history; empty when the card does not show that column. */
  allTimeTotals: AmountTotal[];
}

export interface DashboardCard {
  id: string;
  title: string;
  position: number;
  /** Whether the card shows the all-time column beside the period's figures. */
  showAllTime: boolean;
  rows: CardRow[];
  totals: AmountTotal[];
  /** Movements counted more than once because rows share them. */
  overlapCount: number;
  allTimeTotals: AmountTotal[];
  allTimeOverlapCount: number;
}

export interface DashboardCards {
  from: string;
  to: string;
  cards: DashboardCard[];
}

export interface CardRowInput {
  label: string;
  categoryId: string | null;
  tagId: string | null;
  sign: CardSign;
}

export function useDashboardCards(api: string, enabled = true) {
  return useGet<DashboardCards>(['dashboard', 'cards', api], `/api/dashboard/cards?${api}`, { enabled });
}

/** Every card change refreshes the dashboard's own queries; nothing else depends on them. */
export function useDashboardCardMutations() {
  const queryClient = useQueryClient();
  const refresh = () => queryClient.invalidateQueries({ queryKey: ['dashboard', 'cards'] });
  return {
    create: useApiMutation(
      (body: { title: string; rows: CardRowInput[]; showAllTime?: boolean }) =>
        apiRequest<{ id: string }>('POST', '/api/dashboard/cards', { body }),
      refresh
    ),
    update: useApiMutation(
      ({ id, ...body }: { id: string; title?: string; rows?: CardRowInput[]; showAllTime?: boolean }) =>
        apiRequest<void>('PUT', `/api/dashboard/cards/${encodeURIComponent(id)}`, { body }),
      refresh
    ),
    remove: useApiMutation(
      (id: string) => apiRequest<void>('DELETE', `/api/dashboard/cards/${encodeURIComponent(id)}`),
      refresh
    ),
    reorder: useApiMutation(
      (ids: string[]) => apiRequest<void>('PUT', '/api/dashboard/cards/order', { body: { ids } }),
      refresh
    )
  };
}
