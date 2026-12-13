import type { EvolutionBucket } from '@/hooks/data/classification';
import { formatChange } from '@/lib/format';

export interface EvolutionSeries {
  /** Unique within the chart: the role of the part and its node. */
  key: string;
  name: string;
  nodeId: string | null;
  role: 'Child' | 'Self' | 'Uncategorised';
}

export interface EvolutionRow {
  period: string;
  start: string;
  end: string;
  partial: boolean;
  /** In the node's own direction (spending positive), so a chart and a table agree. */
  total: number;
  parts: Record<string, number>;
  /** Against the bucket a year earlier (the previous year, or the same month); null unless both are whole and there is something to compare with. */
  yoy: number | null;
  count: number;
}

export interface Evolution {
  currency: string | null;
  series: EvolutionSeries[];
  rows: EvolutionRow[];
}

const partKey = (role: string, nodeId: string | null) => `${role}:${nodeId ?? 'none'}`;

/** The currencies that appear anywhere in the buckets, in the order they are first seen. */
export function currenciesOf(buckets: EvolutionBucket[]): string[] {
  const seen: string[] = [];
  for (const bucket of buckets)
    for (const total of bucket.totals) if (!seen.includes(total.currency)) seen.push(total.currency);
  return seen;
}

/** Spending is plotted as a positive amount: an income category keeps its sign, everything else (and a tag whose net is money out) is turned over. */
export function directionSign(kind: string | null, netOverRange: number): 1 | -1 {
  if (kind === 'Income') return 1;
  if (kind === null) return netOverRange < 0 ? -1 : 1;
  return -1;
}

/**
 * The buckets of the evolution as rows and series for one currency: the empty ends of the history are dropped (the series runs up to today), each amount takes the
 * sign of the node's direction, and every row says how it moved against the same period a year earlier.
 */
export function prepareEvolution(
  buckets: EvolutionBucket[],
  currency: string | null,
  sign: 1 | -1,
  granularity: 'month' | 'year'
): Evolution {
  const amountOf = (totals: { currency: string; total: number; count: number }[]) =>
    totals.find((t) => t.currency === currency);
  const filled = buckets.map((b, i) => (amountOf(b.totals) ? i : -1)).filter((i) => i >= 0);
  if (!currency || filled.length === 0) return { currency, series: [], rows: [] };
  const used = buckets.slice(filled[0], filled[filled.length - 1] + 1);

  const series: EvolutionSeries[] = [];
  for (const bucket of used) {
    for (const part of bucket.breakdown) {
      const key = partKey(part.role, part.nodeId);
      if (!series.some((s) => s.key === key))
        series.push({ key, name: part.name, nodeId: part.nodeId, role: part.role });
    }
  }
  // A part that is zero everywhere says nothing.
  const live = series.filter((s) =>
    used.some((b) => {
      const part = b.breakdown.find((p) => partKey(p.role, p.nodeId) === s.key);
      return part && (amountOf(part.totals)?.total ?? 0) !== 0;
    })
  );

  const step = granularity === 'year' ? 1 : 12;
  const rows: EvolutionRow[] = used.map((bucket) => {
    const total = (amountOf(bucket.totals)?.total ?? 0) * sign;
    const parts: Record<string, number> = {};
    for (const s of live) {
      const part = bucket.breakdown.find((p) => partKey(p.role, p.nodeId) === s.key);
      parts[s.key] = (amountOf(part?.totals ?? [])?.total ?? 0) * sign;
    }
    return {
      period: bucket.period,
      start: bucket.start,
      end: bucket.end,
      partial: bucket.partial,
      total,
      parts,
      yoy: null,
      count: amountOf(bucket.totals)?.count ?? 0
    };
  });
  rows.forEach((row, i) => {
    const before = rows[i - step];
    if (before && !row.partial && !before.partial && before.total !== 0)
      row.yoy = (row.total - before.total) / Math.abs(before.total);
  });

  return { currency, series: live, rows };
}

/** A year-over-year change for a table cell: signed percent, or a dash when it cannot be told. */
export function yoyText(ratio: number | null): string {
  return ratio === null ? '—' : formatChange(ratio);
}
