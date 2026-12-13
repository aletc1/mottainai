import { Link } from 'react-router';
import { ChangeBadge } from '@/components/dashboard/change-badge';
import type { TopCategory } from '@/hooks/data/dashboard';
import { NEUTRAL_COLOR } from '@/lib/colors';
import { changeRatio } from '@/lib/cashflow';
import { formatMoney, formatPercent } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';

/** The biggest spending categories of the period, each against what it usually is, with a bar for scale. Every row opens that category in the explorer. */
export function TopCategories({
  categories,
  currency,
  colors,
  inProgress,
  linkTo
}: {
  categories: TopCategory[];
  currency: string;
  colors: Map<string, string>;
  /** The period is still running: spending to date is read as a share of what is usual for the whole period, not as a change. */
  inProgress: boolean;
  /** The explorer address for a node, with the period and holder carried over. */
  linkTo: (nodeId: string | null) => string;
}) {
  const t = useT().home.topCategories;
  const max = Math.max(...categories.map((c) => c.spending), 1);
  if (categories.length === 0) return <p className="text-sm text-muted-foreground">{t.noSpending}</p>;

  return (
    <ol className="space-y-3">
      {categories.map((category) => {
        const color = (category.nodeId && colors.get(category.nodeId)) || NEUTRAL_COLOR;
        const change = changeRatio(category.spending, category.average);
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
              <span className="text-sm font-medium tabular-nums">{formatMoney(category.spending, currency)}</span>
            </div>
            <div className="h-1.5 overflow-hidden rounded-full bg-muted" aria-hidden="true">
              <div
                className="h-full rounded-full"
                style={{ width: `${(category.spending / max) * 100}%`, backgroundColor: color }}
              />
            </div>
            {category.average !== null &&
              (inProgress ? (
                <p className="text-xs text-muted-foreground">
                  <span className="font-medium text-foreground">
                    {category.average > 0 ? formatPercent(category.spending / category.average) : '—'}
                  </span>{' '}
                  {t.ofUsual(formatMoney(category.average, currency))}
                </p>
              ) : (
                <ChangeBadge ratio={change} label={t.vsUsual} />
              ))}
          </li>
        );
      })}
    </ol>
  );
}
