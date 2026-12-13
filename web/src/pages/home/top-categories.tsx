import { Link } from 'react-router';
import { ChangeBadge } from '@/components/dashboard/change-badge';
import { NEUTRAL_COLOR } from '@/lib/colors';
import { changeRatio } from '@/lib/cashflow';
import { formatMoney, formatPercent } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';

/** A row of the ranking: a category (or the uncategorised part, with no id) and what it came to, in the direction of the list. */
export interface RankedCategory {
  nodeId: string | null;
  name: string;
  color: string | null;
  amount: number;
  average: number | null;
  averageToDate: number | null;
  count?: number;
}

/**
 * The biggest categories of the period, for spending or for income: the amount, its share of the total and how it compares with what is usual (to date while the
 * period runs), with a bar for scale. What the rows leave out is one more row, so they add up to the total. Every row opens that category in the explorer.
 */
export function TopCategories({
  categories,
  kind = 'spending',
  total,
  currency,
  colors,
  inProgress,
  linkTo,
  allTo
}: {
  categories: RankedCategory[];
  kind?: 'spending' | 'income';
  /** All the spending (or income) of the period, in this currency. */
  total: number;
  currency: string;
  colors: Map<string, string>;
  /** The period is still running: the usual to compare with is the one scaled to the days gone by. */
  inProgress: boolean;
  /** The explorer address for a node, with the period and holder carried over. */
  linkTo: (nodeId: string | null) => string;
  /** The explorer's first level, for the row that gathers the rest. */
  allTo: string;
}) {
  const t = useT().home.topCategories;
  const empty = kind === 'income' ? t.noIncome : t.noSpending;
  const max = Math.max(...categories.map((c) => c.amount), 1);
  if (categories.length === 0) return <p className="text-sm text-muted-foreground">{empty}</p>;

  const listed = categories.reduce((sum, c) => sum + c.amount, 0);
  const others = Math.round((total - listed) * 100) / 100;
  const share = (value: number) => (total > 0 ? formatPercent(value / total) : '—');

  return (
    <div className="space-y-3">
      <p className="text-sm text-muted-foreground">
        <span className="font-medium tabular-nums text-foreground">{formatMoney(total, currency)}</span> {t.total}
      </p>
      <ol className="space-y-3">
        {categories.map((category) => {
          const color = (category.nodeId && colors.get(category.nodeId)) || NEUTRAL_COLOR;
          const reference = inProgress && category.averageToDate !== null ? category.averageToDate : category.average;
          const toDate = inProgress && category.averageToDate !== null;
          return (
            <li key={category.nodeId ?? 'uncategorised'} className="space-y-1">
              <div className="flex items-baseline justify-between gap-3">
                <Link to={linkTo(category.nodeId)} className="flex min-w-0 items-center gap-2 text-sm hover:underline">
                  <span
                    aria-hidden="true"
                    className="inline-block size-2.5 shrink-0 rounded-xs"
                    style={{ backgroundColor: color }}
                  />
                  <span className="truncate">{category.name || t.uncategorised}</span>
                </Link>
                <span className="shrink-0 text-sm tabular-nums">
                  <span className="font-medium">{formatMoney(category.amount, currency)}</span>{' '}
                  <span
                    className="text-xs text-muted-foreground"
                    title={(kind === 'income' ? t.shareOfIncome : t.shareOfSpending)(share(category.amount))}
                  >
                    · {share(category.amount)}
                  </span>
                </span>
              </div>
              <div className="h-1.5 overflow-hidden rounded-full bg-muted" aria-hidden="true">
                <div
                  className="h-full rounded-full"
                  style={{ width: `${(category.amount / max) * 100}%`, backgroundColor: color }}
                />
              </div>
              {reference !== null && (
                <ChangeBadge
                  ratio={changeRatio(category.amount, reference)}
                  label={
                    toDate
                      ? t.vsUsualToDate(formatMoney(reference, currency))
                      : t.vsUsual(formatMoney(reference, currency))
                  }
                />
              )}
            </li>
          );
        })}
        {Math.abs(others) > 0.005 && (
          <li className="space-y-1 border-t pt-3">
            <div className="flex items-baseline justify-between gap-3">
              <Link to={allTo} className="flex min-w-0 items-center gap-2 text-sm hover:underline">
                <span aria-hidden="true" className="inline-block size-2.5 shrink-0 rounded-xs bg-muted-foreground/40" />
                <span className="truncate">{t.other}</span>
              </Link>
              <span className="shrink-0 text-sm tabular-nums">
                <span className="font-medium">{formatMoney(others, currency)}</span>{' '}
                <span className="text-xs text-muted-foreground">· {share(others)}</span>
              </span>
            </div>
          </li>
        )}
      </ol>
    </div>
  );
}
