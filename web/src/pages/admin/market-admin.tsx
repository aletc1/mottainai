import { useState } from 'react';
import { ErrorNotice } from '@/components/error-notice';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Input } from '@/components/ui/input';
import { Skeleton } from '@/components/ui/skeleton';
import {
  useMarketIssues,
  useMarketRuns,
  useMarketStatus,
  useQueueMarketRun,
  useSetInstrumentClass,
  useSetInstrumentSymbol,
  type MarketIssue
} from '@/hooks/data/market-admin';
import { formatAgo, formatDateTime } from '@/lib/format';

const CLASSES = ['stock', 'etp', 'crypto', 'index', 'commodity', 'cash', 'other'];
const KINDS = [
  { kind: 'Catalogue', label: 'Refresh catalogue' },
  { kind: 'Fx', label: 'Refresh FX rates' },
  { kind: 'Crypto', label: 'Refresh crypto' },
  { kind: 'Warmup', label: 'Warm up profiles' }
];
const VENUES = ['XETR', 'BME', 'XPAR', 'XAMS', 'XMIL', 'XSWX', 'XLON', 'XNYS', 'XNAS', 'COMEX'];

function IssueRow({ issue }: { issue: MarketIssue }) {
  const setClass = useSetInstrumentClass();
  const setSymbol = useSetInstrumentSymbol();
  const [symbol, setSymbolText] = useState('');
  return (
    <li className="space-y-2 px-3 py-2 text-sm">
      <div className="flex flex-wrap items-center gap-2">
        <span className="font-medium">{issue.name}</span>
        <span className="text-xs text-muted-foreground">{issue.isin ?? issue.key}</span>
        <Badge variant="secondary">{issue.reason === 'unclassified' ? 'Class unknown' : 'No Yahoo symbol'}</Badge>
        {issue.rawType && <span className="text-xs text-muted-foreground">catalogue type: {issue.rawType}</span>}
      </div>
      <div className="flex flex-wrap items-center gap-2">
        <label className="flex items-center gap-1.5 text-xs">
          Class
          <select
            className="rounded-md border bg-background px-2 py-1 text-sm"
            value={issue.assetClass}
            disabled={setClass.isPending}
            onChange={(event) => setClass.mutate({ key: issue.key, assetClass: event.target.value })}
          >
            {CLASSES.map((value) => (
              <option key={value} value={value}>
                {value}
              </option>
            ))}
          </select>
        </label>
        <form
          className="flex items-center gap-1.5"
          onSubmit={(event) => {
            event.preventDefault();
            setSymbol.mutate({ key: issue.key, symbol: symbol.trim() }, { onSuccess: () => setSymbolText('') });
          }}
        >
          <Input
            aria-label={`Yahoo symbol for ${issue.name}`}
            className="h-8 w-36"
            placeholder="Yahoo symbol"
            value={symbol}
            maxLength={20}
            onChange={(event) => setSymbolText(event.target.value)}
          />
          <Button
            type="submit"
            size="sm"
            variant="outline"
            disabled={setSymbol.isPending || symbol.trim().length === 0}
          >
            Set
          </Button>
        </form>
      </div>
      <ErrorNotice error={setClass.error ?? setSymbol.error} />
    </li>
  );
}

/** Platform administration of the global market data: how each source is doing, the refresh runs, and what needs a decision. */
export function MarketAdmin() {
  const status = useMarketStatus();
  const runs = useMarketRuns();
  const issues = useMarketIssues();
  const queue = useQueueMarketRun();
  const [venue, setVenue] = useState('XETR');

  return (
    <Card>
      <CardHeader>
        <CardTitle>Market data</CardTitle>
        <CardDescription>Global reference data for the asset explorer. Not a family’s data.</CardDescription>
      </CardHeader>
      <CardContent className="space-y-5">
        {status.isPending && <Skeleton className="h-20 w-full" />}
        <ErrorNotice error={status.error ?? runs.error ?? issues.error} />

        {status.data && (
          <>
            {!status.data.personalUseSources && (
              <Alert>
                <AlertDescription>
                  Personal-use sources are switched off: prices and history are not available.
                </AlertDescription>
              </Alert>
            )}
            <div className="flex flex-wrap gap-2 text-sm">
              {Object.entries(status.data.classCounts).map(([name, count]) => (
                <Badge key={name} variant="secondary">
                  {name} {count}
                </Badge>
              ))}
            </div>
            <ul className="divide-y rounded-lg border empty:hidden" aria-label="Sources">
              {status.data.sources.map((source) => (
                <li key={source.source} className="flex flex-wrap items-center gap-3 px-3 py-2 text-sm">
                  <span className="flex-1 font-medium">{source.source}</span>
                  <Badge variant={source.consecutiveFailures > 0 ? 'destructive' : 'secondary'}>
                    {source.consecutiveFailures > 0
                      ? `${source.consecutiveFailures} failures (${source.lastErrorCode ?? 'error'})`
                      : 'ok'}
                  </Badge>
                  <span className="text-xs text-muted-foreground">last ok {formatAgo(source.lastSuccessAt)}</span>
                </li>
              ))}
            </ul>
          </>
        )}

        <div className="space-y-2">
          <h3 className="text-sm font-medium">Refresh now</h3>
          <div className="flex flex-wrap items-center gap-2">
            {KINDS.map((item) => (
              <Button
                key={item.kind}
                size="sm"
                variant="outline"
                disabled={queue.isPending}
                onClick={() => queue.mutate({ kind: item.kind })}
              >
                {item.label}
              </Button>
            ))}
            <select
              aria-label="Venue"
              className="rounded-md border bg-background px-2 py-1 text-sm"
              value={venue}
              onChange={(event) => setVenue(event.target.value)}
            >
              {VENUES.map((value) => (
                <option key={value} value={value}>
                  {value}
                </option>
              ))}
            </select>
            <Button
              size="sm"
              variant="outline"
              disabled={queue.isPending}
              onClick={() => queue.mutate({ kind: 'EndOfDay', scope: venue })}
            >
              Refresh end of day
            </Button>
          </div>
          {queue.error && (
            <p className="text-sm text-muted-foreground">
              {(queue.error as { code?: string }).code === 'run-already-active'
                ? 'That run is already queued or running.'
                : 'The run could not be queued.'}
            </p>
          )}
          {queue.isSuccess && <p className="text-sm text-muted-foreground">Queued.</p>}
        </div>

        <div className="space-y-2">
          <h3 className="text-sm font-medium">Recent runs</h3>
          {runs.data?.length === 0 && <p className="text-sm text-muted-foreground">No runs yet.</p>}
          <ul className="divide-y rounded-lg border empty:hidden" aria-label="Runs">
            {runs.data?.slice(0, 15).map((run) => (
              <li key={run.id} className="flex flex-wrap items-center gap-3 px-3 py-2 text-sm">
                <span className="font-medium">
                  {run.kind} {run.scope}
                </span>
                <Badge variant={run.status === 'Failed' ? 'destructive' : 'secondary'}>{run.status}</Badge>
                <span className="text-xs text-muted-foreground">
                  {run.trigger} · {formatDateTime(run.createdAt)}
                  {run.total > 0 && ` · ${run.ok}/${run.total} ok, ${run.failed} failed, ${run.skipped} skipped`}
                  {run.errorCode && ` · ${run.errorCode}`}
                </span>
              </li>
            ))}
          </ul>
        </div>

        <div className="space-y-2">
          <h3 className="text-sm font-medium">Needs a decision ({status.data?.issueCount ?? 0})</h3>
          {issues.data?.length === 0 && <p className="text-sm text-muted-foreground">Nothing to review.</p>}
          <ul className="divide-y rounded-lg border empty:hidden" aria-label="Issues">
            {issues.data?.map((issue) => (
              <IssueRow key={`${issue.reason}-${issue.key}`} issue={issue} />
            ))}
          </ul>
        </div>
      </CardContent>
    </Card>
  );
}
