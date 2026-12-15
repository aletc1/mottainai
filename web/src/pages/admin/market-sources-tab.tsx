import { useState } from 'react';
import { ErrorNotice } from '@/components/error-notice';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Badge } from '@/components/ui/badge';
import { Skeleton } from '@/components/ui/skeleton';
import { useMarketRuns, useMarketStatus } from '@/hooks/data/market-admin';
import { formatAgo, formatDateTime } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';
import { isAssetClass } from '@/lib/market';
import { RunActions } from '@/pages/admin/run-actions';

/** The market tab: how each source is doing, what the catalogue holds, and the recent refresh runs (a scrollable list, newest first, filterable by status). */
export function MarketSourcesTab() {
  const m = useT().market;
  const a = m.admin;
  const status = useMarketStatus();
  const runs = useMarketRuns();
  const [runStatus, setRunStatus] = useState('');
  const actions = [
    { kind: 'Catalogue', label: a.refreshCatalogue },
    { kind: 'Fx', label: a.refreshFx },
    { kind: 'Crypto', label: a.refreshCrypto },
    { kind: 'Warmup', label: a.warmup }
  ];
  const statuses = [...new Set((runs.data ?? []).map((run) => run.status))].sort();
  const shown = (runs.data ?? []).filter((run) => runStatus === '' || run.status === runStatus).slice(0, 50);

  return (
    <>
      <RunActions actions={actions} withVenue />
      <p className="text-sm text-muted-foreground">{a.description}</p>
      {status.isPending && <Skeleton className="h-20 w-full" />}
      <ErrorNotice error={status.error ?? runs.error} />

      {status.data && (
        <>
          {!status.data.personalUseSources && (
            <Alert>
              <AlertDescription>{a.personalOff}</AlertDescription>
            </Alert>
          )}
          <div className="flex flex-wrap gap-2 text-sm">
            {Object.entries(status.data.classCounts).map(([name, count]) => (
              <Badge key={name} variant="secondary">
                {isAssetClass(name) ? m.classes[name] : name} {count}
              </Badge>
            ))}
          </div>
          <ul className="divide-y rounded-lg border empty:hidden" aria-label={a.sources}>
            {status.data.sources.map((source) => (
              <li key={source.source} className="flex flex-wrap items-center gap-3 px-3 py-2 text-sm">
                <span className="flex-1 font-medium">{source.source}</span>
                <Badge variant={source.consecutiveFailures > 0 ? 'destructive' : 'secondary'}>
                  {source.consecutiveFailures > 0
                    ? a.failures(source.consecutiveFailures, source.lastErrorCode ?? 'error')
                    : a.ok}
                </Badge>
                <span className="text-xs text-muted-foreground">{a.lastOk(formatAgo(source.lastSuccessAt))}</span>
              </li>
            ))}
          </ul>
        </>
      )}

      <div className="space-y-2">
        <div className="flex flex-wrap items-center gap-3">
          <h3 className="text-sm font-medium">{a.recentRuns}</h3>
          {statuses.length > 1 && (
            <select
              aria-label={a.runStatus}
              className="rounded-md border bg-background px-2 py-1 text-xs"
              value={runStatus}
              onChange={(event) => setRunStatus(event.target.value)}
            >
              <option value="">{a.allStatuses}</option>
              {statuses.map((value) => (
                <option key={value} value={value}>
                  {value}
                </option>
              ))}
            </select>
          )}
        </div>
        {runs.data?.length === 0 && <p className="text-sm text-muted-foreground">{a.noRuns}</p>}
        <ul className="max-h-[28rem] divide-y overflow-y-auto rounded-lg border empty:hidden" aria-label={a.runs}>
          {shown.map((run) => (
            <li key={run.id} className="flex flex-wrap items-center gap-3 px-3 py-2 text-sm">
              <span className="font-medium">
                {run.kind} {run.scope}
              </span>
              <Badge variant={run.status === 'Failed' ? 'destructive' : 'secondary'}>{run.status}</Badge>
              <span className="text-xs text-muted-foreground">
                {a.runLine(run.trigger, formatDateTime(run.createdAt), run.ok, run.total, run.failed, run.skipped)}
                {run.errorCode && ` · ${run.errorCode}`}
              </span>
            </li>
          ))}
        </ul>
      </div>
    </>
  );
}
