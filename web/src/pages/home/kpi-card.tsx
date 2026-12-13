import { ChangeBadge } from '@/components/dashboard/change-badge';
import { Card, CardContent } from '@/components/ui/card';
import { accountLabel } from '@/hooks/data/accounts';
import type { AccountCoverage } from '@/hooks/data/dashboard';
import { formatDate } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';

export interface KpiProps {
  label: string;
  value: string;
  /** Change against the same period a year ago, as a ratio; null when the history does not reach it. */
  lastYear: number | null;
  lastYearLabel: string;
  /** The history starts inside last year's period, so its figure is a lower bound and no change is told from it. */
  lastYearPartial?: boolean;
  /** Where the history starts, overall and per account: what tells a person why last year is only partly covered. */
  coverage?: { historyStart: string | null; accounts: AccountCoverage[] };
  /** Change against the usual (to date while the period runs), as a ratio; null when there is no usual figure to compare with. */
  average: { ratio: number | null; label: string };
}

/** One of the four figures of the home page, with how it stands against last year and against what is usual for the family: always an arrow and a signed percentage. */
export function KpiCard({ label, value, lastYear, lastYearLabel, lastYearPartial, coverage, average }: KpiProps) {
  const t = useT().home.kpi;
  const nothingToCompare = lastYear === null && !lastYearPartial && average.ratio === null;
  return (
    <Card size="sm" role="group" aria-label={label}>
      <CardContent className="space-y-1.5">
        <p className="text-sm text-muted-foreground">{label}</p>
        <p className="text-xl font-semibold tracking-tight tabular-nums sm:text-2xl">{value}</p>
        <div className="space-y-0.5">
          {nothingToCompare ? (
            <p className="text-xs text-muted-foreground">{t.noHistory}</p>
          ) : lastYearPartial ? (
            <Coverage coverage={coverage} />
          ) : (
            <ChangeBadge ratio={lastYear} label={lastYearLabel} />
          )}
          {nothingToCompare ? null : <ChangeBadge ratio={average.ratio} label={average.label} />}
        </div>
      </CardContent>
    </Card>
  );
}

/** Why last year is only partly covered, in words and dates: the day the history starts and, per account, how far back each one reaches. */
function Coverage({ coverage }: { coverage: KpiProps['coverage'] }) {
  const t = useT().home.kpi;
  const accounts = coverage?.accounts ?? [];
  return (
    <details className="text-xs text-muted-foreground">
      <summary className="cursor-pointer">
        {coverage?.historyStart ? t.partlyCoveredFrom(formatDate(coverage.historyStart)) : t.partlyCovered}
      </summary>
      {accounts.length > 0 && (
        <ul className="mt-1 space-y-0.5">
          {accounts.map((account) => (
            <li key={account.accountId} className="flex justify-between gap-2">
              <span className="truncate">{accountLabel(account)}</span>
              <span className="shrink-0 tabular-nums">
                {account.first && account.last
                  ? `${formatDate(account.first)} – ${formatDate(account.last)}`
                  : t.noMovementsYet}
              </span>
            </li>
          ))}
        </ul>
      )}
    </details>
  );
}
