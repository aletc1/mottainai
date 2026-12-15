import type { FocusRange, ValuationPosition } from '@/hooks/data/market-focus';

/** Where today's price sits against the three values: a pure function, so the three cases (below, inside, above) are tested without drawing anything. */
export function positionOf(range: Pick<FocusRange, 'pessimistic' | 'optimistic' | 'price'>): ValuationPosition | null {
  if (range.price === null) return null;
  if (range.price < range.pessimistic) return 'belowPessimistic';
  if (range.price > range.optimistic) return 'aboveOptimistic';
  return 'withinRange';
}

/** The place of each mark on the bar, in percent. The scale always holds the price, so a price outside the range is still drawn, at the edge. */
export function barLayout(range: Pick<FocusRange, 'pessimistic' | 'base' | 'optimistic' | 'price'>) {
  const values = [range.pessimistic, range.base, range.optimistic, ...(range.price === null ? [] : [range.price])];
  const lo = Math.min(...values);
  const hi = Math.max(...values);
  const pad = (hi - lo) * 0.08;
  const min = lo - pad;
  const span = hi - lo + pad * 2;
  const at = (value: number) => (span === 0 ? 50 : ((value - min) / span) * 100);
  return {
    pessimistic: at(range.pessimistic),
    base: at(range.base),
    optimistic: at(range.optimistic),
    price: range.price === null ? null : at(range.price)
  };
}
