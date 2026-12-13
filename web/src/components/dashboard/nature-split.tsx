import type { NatureSplit as NatureSplitData } from '@/hooks/data/dashboard';
import { NATURE_COLORS } from '@/lib/colors';
import { formatMoney, formatPercent } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';

const parts = [
  { key: 'fixed', color: NATURE_COLORS.Fixed },
  { key: 'essential', color: NATURE_COLORS.Essential },
  { key: 'discretionary', color: NATURE_COLORS.Discretionary },
  { key: 'unassigned', color: NATURE_COLORS.Unassigned }
] as const;

/** Spending split by how avoidable it is: a single 100 % bar with each part named, with its amount and share, underneath. */
export function NatureSplit({ nature, currency }: { nature: NatureSplitData; currency: string }) {
  const t = useT().dashboard.nature;
  const total = parts.reduce((sum, part) => sum + Math.max(0, nature[part.key]), 0);
  if (total <= 0) return <p className="text-sm text-muted-foreground">{t.noSpending}</p>;

  return (
    <div className="space-y-3">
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
              {t[part.key]}
            </dt>
            <dd className="tabular-nums">
              {formatMoney(nature[part.key], currency)}{' '}
              <span className="text-muted-foreground">· {formatPercent(nature[part.key] / total)}</span>
            </dd>
          </div>
        ))}
        <div className="flex items-center justify-between gap-3 border-t pt-1.5 font-medium">
          <dt>{t.total}</dt>
          <dd className="tabular-nums">{formatMoney(total, currency)}</dd>
        </div>
      </dl>
    </div>
  );
}
