import type { FocusRange } from '@/hooks/data/market-focus';
import { useT } from '@/lib/i18n/use-t';
import { cn } from '@/lib/utils';
import { barLayout, positionOf } from '@/pages/market/focus/valuation-layout';

const NUMBER = new Intl.NumberFormat('es-ES', {
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
  useGrouping: 'always'
});

/**
 * The valuation range as a small horizontal bar: three ticks (low, base, high) and a marker for today's price. Neutral on purpose: no green, no red, and the position is said in words for a screen reader.
 * The values are in the accounts' currency, the same as the price on the bar.
 */
export function ValuationBar({ range, size = 'compact' }: { range: FocusRange; size?: 'compact' | 'full' }) {
  const t = useT().market.focus;
  const layout = barLayout(range);
  const position = positionOf(range);
  const words =
    position === 'belowPessimistic'
      ? t.bar.below
      : position === 'aboveOptimistic'
        ? t.bar.above
        : position === 'withinRange'
          ? t.bar.within
          : '';
  const low = NUMBER.format(range.pessimistic);
  const base = NUMBER.format(range.base);
  const high = NUMBER.format(range.optimistic);
  const label =
    range.price === null
      ? t.bar.noPrice(`${low} ${range.currency}`, `${base} ${range.currency}`, `${high} ${range.currency}`)
      : t.bar.label(
          `${NUMBER.format(range.price)} ${range.currency}`,
          `${low} ${range.currency}`,
          `${base} ${range.currency}`,
          `${high} ${range.currency}`,
          words
        );
  const full = size === 'full';

  return (
    <div className={cn('space-y-1', full ? 'w-full' : 'w-40')} data-position={position ?? 'none'}>
      <div role="img" aria-label={label} className={cn('relative', full ? 'h-8' : 'h-5')}>
        <div className="absolute inset-x-0 top-1/2 h-1.5 -translate-y-1/2 rounded-full bg-muted" aria-hidden="true" />
        <div
          className="absolute top-1/2 h-1.5 -translate-y-1/2 rounded-full bg-foreground/25"
          style={{ left: `${layout.pessimistic}%`, width: `${layout.optimistic - layout.pessimistic}%` }}
          aria-hidden="true"
        />
        {(['pessimistic', 'base', 'optimistic'] as const).map((tick) => (
          <span
            key={tick}
            className={cn(
              'absolute top-1/2 w-0.5 -translate-x-1/2 -translate-y-1/2 bg-foreground/60',
              tick === 'base' ? 'h-4' : 'h-3'
            )}
            style={{ left: `${layout[tick]}%` }}
            aria-hidden="true"
          />
        ))}
        {layout.price !== null && (
          <span
            data-testid="price-marker"
            className={cn(
              'absolute top-1/2 -translate-x-1/2 -translate-y-1/2 rounded-full border-2 border-background bg-foreground ring-1 ring-foreground',
              full ? 'size-4' : 'size-3'
            )}
            style={{ left: `${layout.price}%` }}
            aria-hidden="true"
          />
        )}
      </div>
      <p className={cn('tabular-nums text-muted-foreground', full ? 'text-sm' : 'text-xs')} aria-hidden="true">
        {full
          ? `${t.block.low} ${low} · ${t.block.base} ${base} · ${t.block.high} ${high} ${range.currency}`
          : `${low} · ${base} · ${high}`}
      </p>
    </div>
  );
}
