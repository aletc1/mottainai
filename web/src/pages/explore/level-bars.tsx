import { ChevronRight } from 'lucide-react';
import { Link } from 'react-router';
import { NEUTRAL_COLOR } from '@/lib/colors';
import { formatMoney, formatPercent } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';

export interface Bar {
  key: string;
  name: string;
  color: string | null;
  value: number;
  count: number;
  /** Where a click goes; null for a row that is not a place (what sits directly on a node). */
  to: string | null;
  note?: string;
}

/**
 * One level of the explorer as rows: a swatch, the name, the amount, its share of the level and a bar for scale. Each row is a link, so a keyboard and a
 * screen reader get the drill-down for free; the amount is written, never only drawn.
 */
export function LevelBars({
  bars,
  currency,
  total,
  whole,
  parentName
}: {
  bars: Bar[];
  currency: string;
  /** What the level adds up to: each row's share is taken from it. */
  total: number;
  /** Everything the page is about (all spending, or all income): below the first level each row also says how much of it the row is. */
  whole?: number;
  /** The node the level hangs from, to say what the first share is of; none at the first level. */
  parentName?: string;
}) {
  const t = useT().explore;
  const max = Math.max(...bars.map((b) => Math.abs(b.value)), 1);

  return (
    <ul className="divide-y rounded-lg border">
      {bars.map((bar) => {
        const color = bar.color ?? NEUTRAL_COLOR;
        const content = (
          <div className="space-y-1.5 px-3 py-2.5">
            <div className="flex items-baseline justify-between gap-3">
              <span className="flex min-w-0 items-center gap-2 text-sm">
                <span
                  aria-hidden="true"
                  className="inline-block size-2.5 shrink-0 rounded-xs"
                  style={{ backgroundColor: color }}
                />
                <span className="truncate">{bar.name || t.uncategorised}</span>
                {bar.note && <span className="shrink-0 text-xs text-muted-foreground">{bar.note}</span>}
              </span>
              <span className="flex shrink-0 items-center gap-1 text-sm tabular-nums">
                <span className="font-medium">{formatMoney(bar.value, currency)}</span>
                {total > 0 && bar.value > 0 && (
                  <span className="text-xs text-muted-foreground">
                    · {formatPercent(bar.value / total)}
                    {parentName ? ` ${t.ofParent(parentName)}` : ''}
                    {parentName && whole && whole > 0 ? ` · ${t.ofWhole(formatPercent(bar.value / whole))}` : ''}
                  </span>
                )}
                {bar.to && <ChevronRight className="size-4 text-muted-foreground" aria-hidden="true" />}
              </span>
            </div>
            <div className="h-1.5 overflow-hidden rounded-full bg-muted" aria-hidden="true">
              <div
                className="h-full rounded-full"
                style={{ width: `${(Math.max(bar.value, 0) / max) * 100}%`, backgroundColor: color }}
              />
            </div>
          </div>
        );
        return (
          <li key={bar.key}>
            {bar.to ? (
              <Link to={bar.to} className="block hover:bg-muted/50 focus-visible:bg-muted/50">
                {content}
              </Link>
            ) : (
              content
            )}
          </li>
        );
      })}
    </ul>
  );
}
