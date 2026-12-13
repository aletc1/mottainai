import { ChangeBadge } from '@/components/dashboard/change-badge';
import { Card, CardContent } from '@/components/ui/card';
import { formatPercent } from '@/lib/format';

export interface KpiProps {
  label: string;
  value: string;
  /** Change against the same period a year ago, as a ratio; null when the history does not reach it. */
  lastYear: number | null;
  lastYearLabel: string;
  /** The history starts inside last year's period, so its figure is a lower bound and no change is told from it. */
  lastYearPartial?: boolean;
  /** Change against the typical period, or (while the period runs) how much of a typical one is behind us. */
  average:
    | { kind: 'change'; ratio: number | null; label: string }
    | { kind: 'progress'; ratio: number; typical: string }
    /** A to-date figure with no fair reference in a whole typical period (a net is a difference of two to-date figures). */
    | { kind: 'none' };
}

/** One of the four figures of the home page, with how it stands against last year and against what is usual for the family. */
export function KpiCard({ label, value, lastYear, lastYearLabel, lastYearPartial, average }: KpiProps) {
  const nothingToCompare =
    lastYear === null &&
    !lastYearPartial &&
    (average.kind === 'none' || (average.kind === 'change' && average.ratio === null));
  return (
    <Card size="sm" role="group" aria-label={label}>
      <CardContent className="space-y-1.5">
        <p className="text-sm text-muted-foreground">{label}</p>
        <p className="text-xl font-semibold tracking-tight tabular-nums sm:text-2xl">{value}</p>
        <div className="space-y-0.5">
          {nothingToCompare ? (
            <p className="text-xs text-muted-foreground">No earlier history to compare with yet</p>
          ) : lastYearPartial ? (
            <p className="text-xs text-muted-foreground">Last year is only partly covered by the history</p>
          ) : (
            <ChangeBadge ratio={lastYear} label={lastYearLabel} />
          )}
          {nothingToCompare || average.kind === 'none' ? null : average.kind === 'change' ? (
            <ChangeBadge ratio={average.ratio} label={average.label} />
          ) : (
            <div className="space-y-1">
              <p className="text-xs text-muted-foreground">
                <span className="font-medium text-foreground">{formatPercent(average.ratio)}</span> of a typical period
                ({average.typical})
              </p>
              <div
                role="progressbar"
                aria-label={`${label}: share of a typical period`}
                aria-valuemin={0}
                aria-valuemax={100}
                aria-valuenow={Math.min(100, Math.round(average.ratio * 100))}
                className="h-1.5 overflow-hidden rounded-full bg-muted"
              >
                <div
                  className="h-full rounded-full bg-foreground/70"
                  style={{ width: `${Math.min(100, Math.round(average.ratio * 100))}%` }}
                />
              </div>
            </div>
          )}
        </div>
      </CardContent>
    </Card>
  );
}
