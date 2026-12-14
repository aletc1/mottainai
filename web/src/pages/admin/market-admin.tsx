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
  type FundamentalsCoverage,
  type MarketIssue
} from '@/hooks/data/market-admin';
import { formatAgo, formatDateTime } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';
import { isAssetClass, sourceName } from '@/lib/market';
import { CompanyOverrides } from '@/pages/admin/company-overrides';
import { FunnelAdmin } from '@/pages/admin/funnel-admin';

const CLASSES = ['stock', 'etp', 'crypto', 'index', 'commodity', 'cash', 'other'];
const VENUES = ['XETR', 'BME', 'XPAR', 'XAMS', 'XMIL', 'XSWX', 'XLON', 'XNYS', 'XNAS', 'COMEX'];

function IssueRow({ issue }: { issue: MarketIssue }) {
  const m = useT().market;
  const a = m.admin;
  const setClass = useSetInstrumentClass();
  const setSymbol = useSetInstrumentSymbol();
  const [symbol, setSymbolText] = useState('');
  return (
    <li className="space-y-2 px-3 py-2 text-sm">
      <div className="flex flex-wrap items-center gap-2">
        <span className="font-medium">{issue.name}</span>
        <span className="text-xs text-muted-foreground">{issue.isin ?? issue.key}</span>
        <Badge variant="secondary">{issue.reason === 'unclassified' ? a.classUnknown : a.noSymbol}</Badge>
        {issue.rawType && <span className="text-xs text-muted-foreground">{a.catalogueType(issue.rawType)}</span>}
      </div>
      <div className="flex flex-wrap items-center gap-2">
        <label className="flex items-center gap-1.5 text-xs">
          {a.class}
          <select
            className="rounded-md border bg-background px-2 py-1 text-sm"
            value={issue.assetClass}
            disabled={setClass.isPending}
            onChange={(event) => setClass.mutate({ key: issue.key, assetClass: event.target.value })}
          >
            {CLASSES.map((value) => (
              <option key={value} value={value}>
                {m.badge[value as keyof typeof m.badge]}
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
            aria-label={a.symbolFor(issue.name)}
            className="h-8 w-36"
            placeholder={a.symbolPlaceholder}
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
            {a.set}
          </Button>
        </form>
      </div>
      <ErrorNotice error={setClass.error ?? setSymbol.error} />
    </li>
  );
}

function CoverageTable({ coverage }: { coverage: FundamentalsCoverage[] }) {
  const a = useT().market.admin;
  const sources = [...new Set(coverage.flatMap((row) => Object.keys(row.withFourYears)))].sort();
  const regions = useT().market.admin.regions as Record<string, string>;
  return (
    <div className="space-y-2">
      <h3 className="text-sm font-medium">{a.coverage.title}</h3>
      <div className="overflow-x-auto">
        <table className="w-full text-sm">
          <caption className="sr-only">{a.coverage.caption}</caption>
          <thead>
            <tr className="border-b text-left text-muted-foreground">
              <th scope="col" className="py-1.5 pr-3 font-medium">
                {a.coverage.region}
              </th>
              {[
                a.coverage.stocks,
                a.coverage.withSymbol,
                a.coverage.withCap,
                a.coverage.inUniverse,
                a.coverage.withoutSector
              ].map((label) => (
                <th key={label} scope="col" className="py-1.5 pl-3 text-right font-medium">
                  {label}
                </th>
              ))}
              {sources.map((source) => (
                <th key={source} scope="col" className="py-1.5 pl-3 text-right font-medium">
                  {a.coverage.withYears(sourceName(source))}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {coverage.map((row) => (
              <tr key={row.region || 'none'} className="border-b last:border-0">
                <th scope="row" className="py-1.5 pr-3 text-left font-normal">
                  {row.region ? (regions[row.region] ?? row.region) : a.coverage.noRegion}
                </th>
                {[row.stocks, row.withSymbol, row.withCap, row.inUniverse, row.withoutSector].map((value, index) => (
                  <td key={index} className="py-1.5 pl-3 text-right tabular-nums">
                    {value}
                  </td>
                ))}
                {sources.map((source) => (
                  <td key={source} className="py-1.5 pl-3 text-right tabular-nums">
                    {row.withFourYears[source] ?? 0}
                  </td>
                ))}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}

/** Platform administration of the global market data: how each source is doing, the refresh runs, and what needs a decision. */
export function MarketAdmin() {
  const m = useT().market;
  const a = m.admin;
  const kinds = [
    { kind: 'Catalogue', label: a.refreshCatalogue },
    { kind: 'Fx', label: a.refreshFx },
    { kind: 'Crypto', label: a.refreshCrypto },
    { kind: 'Warmup', label: a.warmup },
    { kind: 'Fundamentals', label: a.refreshFundamentals },
    { kind: 'Gleif', label: a.refreshIssuers },
    { kind: 'Funnel', label: a.refreshFunnel }
  ];
  const status = useMarketStatus();
  const runs = useMarketRuns();
  const issues = useMarketIssues();
  const queue = useQueueMarketRun();
  const [venue, setVenue] = useState('XETR');

  return (
    <Card>
      <CardHeader>
        <CardTitle>{a.title}</CardTitle>
        <CardDescription>{a.description}</CardDescription>
      </CardHeader>
      <CardContent className="space-y-5">
        {status.isPending && <Skeleton className="h-20 w-full" />}
        <ErrorNotice error={status.error ?? runs.error ?? issues.error} />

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
            {status.data.coverage.length > 0 && <CoverageTable coverage={status.data.coverage} />}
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
          <h3 className="text-sm font-medium">{a.refreshNow}</h3>
          <div className="flex flex-wrap items-center gap-2">
            {kinds.map((item) => (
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
              aria-label={a.venue}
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
              {a.refreshEod}
            </Button>
          </div>
          <ErrorNotice error={queue.error} />
          {queue.isSuccess && <p className="text-sm text-muted-foreground">{a.queued}</p>}
        </div>

        <div className="space-y-2">
          <h3 className="text-sm font-medium">{a.recentRuns}</h3>
          {runs.data?.length === 0 && <p className="text-sm text-muted-foreground">{a.noRuns}</p>}
          <ul className="divide-y rounded-lg border empty:hidden" aria-label={a.runs}>
            {runs.data?.slice(0, 15).map((run) => (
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

        <FunnelAdmin />

        <CompanyOverrides />

        <div className="space-y-2">
          <h3 className="text-sm font-medium">{a.needsDecision(status.data?.issueCount ?? 0)}</h3>
          {issues.data?.length === 0 && <p className="text-sm text-muted-foreground">{a.nothing}</p>}
          <ul className="divide-y rounded-lg border empty:hidden" aria-label={a.issues}>
            {issues.data?.map((issue) => (
              <IssueRow key={`${issue.reason}-${issue.key}`} issue={issue} />
            ))}
          </ul>
        </div>
      </CardContent>
    </Card>
  );
}
