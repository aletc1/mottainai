import { useGet } from '@/hooks/core';

export interface AmountTotal {
  currency: string;
  total: number;
  count: number;
}

export interface BreakdownItem {
  nodeId: string | null;
  name: string;
  path: string;
  /** `Child`, `Self` (movements on the node itself) or `Uncategorised` (whole category tree only). */
  role: 'Child' | 'Self' | 'Uncategorised';
  totals: AmountTotal[];
}

export interface NodeSummary {
  kind: string;
  nodeId: string | null;
  path: string;
  totals: AmountTotal[];
  breakdown: BreakdownItem[];
  /** Pending movements, apart: totals count booked movements only. */
  pending: AmountTotal[];
  childrenOverlap: boolean;
  overlapCount: number;
}

export interface EvolutionBucket {
  period: string;
  start: string;
  end: string;
  partial: boolean;
  totals: AmountTotal[];
  breakdown: BreakdownItem[];
}

export interface NodeEvolution {
  kind: string;
  nodeId: string | null;
  path: string;
  granularity: 'month' | 'year';
  buckets: EvolutionBucket[];
  childrenOverlap: boolean;
}

function query(tree: 'category' | 'tag', nodeId: string | null, extra: Record<string, string>) {
  const params = new URLSearchParams({ tree });
  if (nodeId) params.set('nodeId', nodeId);
  for (const [key, value] of Object.entries(extra)) if (value) params.set(key, value);
  return params.toString();
}

/** The holder of the dashboard (`''`, `joint` or a member id) as the totals endpoints take it. */
function holderParams(holder: string): Record<string, string> {
  if (holder === 'joint') return { joint: 'true' };
  return holder ? { holderId: holder } : {};
}

export function useNodeSummary(tree: 'category' | 'tag', nodeId: string | null, from: string, to: string, holder = '') {
  const q = query(tree, nodeId, { from, to, ...holderParams(holder) });
  return useGet<NodeSummary>(['classification', 'summary', q], `/api/classification/summary?${q}`);
}

export function useNodeEvolution(
  tree: 'category' | 'tag',
  nodeId: string | null,
  granularity: 'month' | 'year',
  holder = '',
  range: { from: string; to: string } | null = null
) {
  const q = query(tree, nodeId, { granularity, breakdown: 'true', ...(range ?? {}), ...holderParams(holder) });
  return useGet<NodeEvolution>(['classification', 'evolution', q], `/api/classification/evolution?${q}`);
}

/** The amount of a total in one currency, or the first one when none is named. */
export function totalIn(totals: AmountTotal[], currency?: string): AmountTotal | undefined {
  return currency ? totals.find((t) => t.currency === currency) : totals[0];
}
