import { Link } from 'react-router';
import type { NatureSplit as NatureSplitData } from '@/hooks/data/dashboard';
import { NATURE_COLORS } from '@/lib/colors';
import { formatMoney, formatPercent } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';
import type { NatureKey } from '@/lib/nature';

const parts = [
  { key: 'fixed', color: NATURE_COLORS.Fixed },
  { key: 'essential', color: NATURE_COLORS.Essential },
  { key: 'discretionary', color: NATURE_COLORS.Discretionary },
  { key: 'variable', color: NATURE_COLORS.Variable },
  { key: 'unassigned', color: NATURE_COLORS.Unassigned }
] as const satisfies readonly { key: NatureKey; color: string }[];

/**
 * Spending split by how avoidable it is: a single 100 % bar with each part named, with its amount and share, underneath, and the total they add up to. With
 * `exploreTo` and `movementsTo` each part opens the explorer, or the list of its movements, limited to it.
 */
export function NatureSplit({
  nature,
  currency,
  exploreTo,
  movementsTo,
  selected = '',
  onSelect,
  showTotal = true
}: {
  nature: NatureSplitData;
  currency: string;
  exploreTo?: (key: NatureKey) => string;
  movementsTo?: (key: NatureKey) => string;
  /** With `onSelect` each part gets a tick box: ticking one narrows the page to it, unticking it (null) shows everything again. One part at a time. */
  selected?: NatureKey | '';
  onSelect?: (key: NatureKey | null) => void;
  /** Off where the page already shows the figure the parts add up to. */
  showTotal?: boolean;
}) {
  const t = useT().dashboard.nature;
  const total = parts.reduce((sum, part) => sum + Math.max(0, nature[part.key]), 0);
  if (total <= 0) return <p className="text-sm text-muted-foreground">{t.noSpending}</p>;

  return (
    <div className="space-y-3">
      {showTotal && (
        <p className="text-sm text-muted-foreground">
          <span className="font-medium tabular-nums text-foreground">{formatMoney(total, currency)}</span> {t.total}
        </p>
      )}
      <div className="flex h-3 gap-0.5 overflow-hidden rounded-full" role="presentation">
        {parts.map((part) =>
          nature[part.key] > 0 ? (
            <div
              key={part.key}
              style={{ width: `${(nature[part.key] / total) * 100}%`, backgroundColor: part.color }}
            />
          ) : null
        )}
      </div>
      <dl className="grid gap-1.5 text-sm">
        {parts.map((part) => (
          <div key={part.key} className="flex items-center justify-between gap-3">
            <dt className="flex items-center gap-2">
              <span
                aria-hidden="true"
                className="inline-block size-2.5 rounded-xs"
                style={{ backgroundColor: part.color }}
              />
              {onSelect ? (
                <label className="flex cursor-pointer items-center gap-2">
                  <input
                    type="checkbox"
                    className="size-4"
                    checked={selected === part.key}
                    disabled={selected !== part.key && nature[part.key] <= 0}
                    onChange={(event) => onSelect(event.target.checked ? part.key : null)}
                  />
                  {t[part.key]}
                </label>
              ) : exploreTo && nature[part.key] > 0 ? (
                <Link to={exploreTo(part.key)} className="hover:underline">
                  {t[part.key]}
                </Link>
              ) : (
                t[part.key]
              )}
            </dt>
            <dd className="tabular-nums">
              {formatMoney(nature[part.key], currency)}{' '}
              <span className="text-muted-foreground">· {formatPercent(nature[part.key] / total)}</span>
              {movementsTo && nature[part.key] > 0 && (
                <>
                  {' '}
                  <Link
                    to={movementsTo(part.key)}
                    aria-label={t.movementsOf(t[part.key])}
                    className="ml-1 text-xs text-muted-foreground underline underline-offset-4"
                  >
                    {t.movements}
                  </Link>
                </>
              )}
            </dd>
          </div>
        ))}
      </dl>
    </div>
  );
}
