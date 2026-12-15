import type { CheckSummary } from '@/hooks/data/market';
import { useT } from '@/lib/i18n/use-t';
import { cn } from '@/lib/utils';
import { STYLES } from '@/pages/market/checks/check-level-styles';

/** How many of a stock's checks are alerts, warnings and fine, as three icons with their counts (never a grade). The icons are the only colour of the lists; the group is read as one sentence. */
export function ChecksCounts({ summary }: { summary: CheckSummary | null | undefined }) {
  const t = useT().market.focus.list;
  const c = summary?.total;
  if (!c) return <span className="text-xs text-muted-foreground">{t.noChecks}</span>;
  const entries = [
    { level: 'Alert' as const, count: c.alerts },
    { level: 'Warn' as const, count: c.warnings },
    { level: 'Ok' as const, count: c.ok }
  ];
  return (
    <span
      role="img"
      aria-label={t.checksCounts(c.alerts, c.warnings, c.ok)}
      className="inline-flex items-center gap-2 text-sm tabular-nums"
    >
      {entries.map(({ level, count }) => {
        const { icon: Icon, className } = STYLES[level];
        return (
          <span key={level} className="inline-flex items-center gap-0.5" aria-hidden="true">
            <Icon className={cn('size-4', className)} />
            {count}
          </span>
        );
      })}
    </span>
  );
}
