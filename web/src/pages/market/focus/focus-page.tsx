import { ChevronLeft, ChevronRight, Info } from 'lucide-react';
import { useEffect, useId, useState } from 'react';
import { Link, useSearchParams } from 'react-router';
import { ErrorNotice } from '@/components/error-notice';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Skeleton } from '@/components/ui/skeleton';
import { ApiError } from '@/hooks/core';
import {
  useFocusChanges,
  useFocusList,
  useFunnelRuns,
  type FocusList,
  type FunnelRuns
} from '@/hooks/data/market-focus';
import { useOnline } from '@/hooks/use-online';
import { formatDay } from '@/lib/format';
import { formatScope, isGlobalScope, parseScope, usesRegionStanding, type FocusScope } from '@/lib/focus-scope';
import { useT } from '@/lib/i18n/use-t';
import { loadStoredFocus, saveStoredFocus } from '@/lib/stored-focus';
import { isGuid } from '@/lib/utils';
import { MarketTabs } from '@/pages/market/market-tabs';
import { FocusRows } from '@/pages/market/focus/focus-rows';
import { HowDialog } from '@/pages/market/focus/how-dialog';
import { MovementsPanel } from '@/pages/market/focus/movements-panel';
import { scopeName } from '@/pages/market/focus/scope-name';
import { ScopeSelector } from '@/pages/market/focus/scope-selector';

function errorCode(error: Error | null): string | undefined {
  return error instanceof ApiError ? error.code : undefined;
}

/** The week bar: which screen is shown, the neighbours and the list of past ones, and what the data behind it was. */
function WeekBar({
  list,
  runs,
  currentRun,
  onRun
}: {
  list: FocusList | undefined;
  runs: FunnelRuns | undefined;
  currentRun: string | null;
  onRun: (run: string | null) => void;
}) {
  const t = useT();
  const w = t.market.focus.week;
  const [open, setOpen] = useState(false);
  const [how, setHow] = useState(false);
  const infoId = useId();
  const published = runs?.runs ?? [];
  const index = published.findIndex((run) => run.id === currentRun);
  const older = index >= 0 ? published[index + 1] : undefined;
  const newer = index > 0 ? published[index - 1] : undefined;

  return (
    <div className="space-y-2">
      <div className="flex flex-wrap items-center gap-2">
        <Button
          variant="outline"
          size="icon"
          aria-label={w.previous}
          disabled={!older}
          onClick={() => older && onRun(older.id)}
        >
          <ChevronLeft />
        </Button>
        <p className="min-w-40 text-center text-sm font-medium" aria-live="polite">
          {list ? w.runOf(formatDay(list.run.asOf)) : ''}
        </p>
        <Button
          variant="outline"
          size="icon"
          aria-label={w.next}
          disabled={!newer}
          onClick={() => newer && onRun(index - 1 === 0 ? null : newer.id)}
        >
          <ChevronRight />
        </Button>
        {published.length > 1 && (
          <select
            aria-label={w.pick}
            value={currentRun ?? ''}
            onChange={(event) => onRun(event.target.value === published[0]?.id ? null : event.target.value)}
            className="min-h-9 rounded-md border bg-background px-2 text-sm focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none"
          >
            {published.map((run) => (
              <option key={run.id} value={run.id}>
                {w.option(formatDay(run.asOf), run.paramsVersion)}
              </option>
            ))}
          </select>
        )}
        {list && <span className="text-xs text-muted-foreground">{w.version(list.run.paramsVersion)}</span>}
        <button
          type="button"
          aria-expanded={open}
          aria-controls={infoId}
          aria-label={w.explainLabel}
          onClick={() => setOpen((value) => !value)}
          className="rounded-full p-1 text-muted-foreground hover:text-foreground focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none"
        >
          <Info className="size-4" aria-hidden="true" />
        </button>
      </div>
      {open && (
        <div id={infoId} className="space-y-2 rounded-lg bg-muted px-3 py-2 text-sm">
          <p>{w.explain.join(' ')}</p>
          <Button variant="link" size="sm" className="h-auto p-0" onClick={() => setHow(true)}>
            {w.howLink}
          </Button>
        </div>
      )}
      {how && list && <HowDialog parameters={list.data.parameters} onClose={() => setHow(false)} />}
    </div>
  );
}

function DataDates({ list, scope }: { list: FocusList; scope: FocusScope }) {
  const t = useT();
  const w = t.market.focus.week;
  const regions = scope.region ? [scope.region] : list.data.rankedRegions;
  const lines = regions
    .filter((region) => list.data.fundamentalsAsOf[region] && list.data.pricesAsOf[region])
    .map((region) => {
      const accounts = list.data.fundamentalsAsOf[region];
      const prices = list.data.pricesAsOf[region];
      return w.regionData(
        t.market.focus.regions[region] ?? region,
        w.range(formatDay(accounts.oldest), formatDay(accounts.newest)),
        w.range(formatDay(prices.oldest), formatDay(prices.newest))
      );
    });
  if (lines.length === 0) return null;
  return (
    <ul className="space-y-0.5 text-xs text-muted-foreground" data-testid="focus-data-dates">
      {lines.map((line) => (
        <li key={line}>{line}</li>
      ))}
    </ul>
  );
}

/** The (i) of the list: what the score is, in plain words. */
function ScoreInfo() {
  const l = useT().market.focus.list;
  const [open, setOpen] = useState(false);
  const id = useId();
  return (
    <div className="space-y-1">
      <button
        type="button"
        aria-expanded={open}
        aria-controls={id}
        aria-label={l.scoreLabel}
        onClick={() => setOpen((value) => !value)}
        className="rounded-full p-1 text-muted-foreground hover:text-foreground focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none"
      >
        <Info className="size-4" aria-hidden="true" />
      </button>
      {open && (
        <p id={id} className="rounded-lg bg-muted px-3 py-2 text-sm">
          {l.scoreInfo}
        </p>
      )}
    </div>
  );
}

function Notes() {
  const f = useT().market.focus;
  return (
    <ul className="space-y-1 border-t pt-4 text-xs text-muted-foreground" data-testid="focus-notes">
      {f.fixedNotes.map((note) => (
        <li key={note}>{note}</li>
      ))}
    </ul>
  );
}

/** "En el foco": the weekly lists. The scope, the week and the filters are all in the address, so a link can be shared with the other member of the family. */
export function FocusPage() {
  const t = useT();
  const f = t.market.focus;
  const online = useOnline();
  const [params, setParams] = useSearchParams();
  const scopeParam = params.get('scope');
  const parsed = parseScope(scopeParam);
  const scope: FocusScope = parsed ?? {};
  const scopeText = formatScope(scope);
  const runParam = params.get('run');
  const run = isGuid(runParam ?? undefined) ? runParam : null;
  const badRun = runParam !== null && run === null;
  const filters = { noAlerts: params.get('noAlerts') === '1', noDebtAlerts: params.get('noDebtAlerts') === '1' };
  const valid = parsed !== null && !badRun;

  const update = (changes: Record<string, string | null>) =>
    setParams(
      (previous) => {
        const next = new URLSearchParams(previous);
        for (const [key, value] of Object.entries(changes)) {
          if (value) next.set(key, value);
          else next.delete(key);
        }
        return next;
      },
      { replace: true }
    );

  const runs = useFunnelRuns();
  const list = useFocusList(scopeText, run, filters, valid);
  const changes = useFocusChanges(scopeText, run, valid);
  const data = list.data;
  const currentRun = run ?? data?.run.id ?? runs.data?.runs[0]?.id ?? null;

  // The last list that loaded is kept on this device, for when it is offline (public data only, listed on the privacy notice).
  useEffect(() => {
    if (data && !list.isPlaceholderData) saveStoredFocus(scopeText, data);
  }, [data, list.isPlaceholderData, scopeText]);

  const code = errorCode(list.error);
  const offline = !online && !data;
  const stored = offline ? loadStoredFocus() : null;
  const lastAttempt = runs.data?.lastAttempt;
  const failedAfter = lastAttempt?.status === 'Failed' && (!data || new Date(lastAttempt.at) > new Date(data.run.asOf));
  const unranked = data && scope.region && !data.data.rankedRegions.includes(scope.region);
  const name = scopeName(scope, t);

  const setScope = (next: FocusScope) => update({ scope: isGlobalScope(next) ? null : formatScope(next) });

  return (
    <div className="space-y-5">
      <MarketTabs />
      <header className="space-y-1">
        <h1 className="text-2xl font-semibold tracking-tight">{f.title}</h1>
        <p className="text-sm text-muted-foreground">{f.lead}</p>
        <p className="text-sm text-muted-foreground">{f.coreSatellite}</p>
      </header>

      <ScopeSelector scope={scope} indexKeys={runs.data?.indexKeys ?? []} onChange={setScope} />
      <WeekBar list={data} runs={runs.data} currentRun={currentRun} onRun={(next) => update({ run: next })} />
      {data && <DataDates list={data} scope={scope} />}

      <div className="flex flex-wrap items-center gap-2" role="group" aria-label={f.filters.label}>
        {(
          [
            ['noAlerts', f.filters.noAlerts],
            ['noDebtAlerts', f.filters.noDebtAlerts]
          ] as const
        ).map(([key, label]) => (
          <button
            key={key}
            type="button"
            aria-pressed={filters[key]}
            onClick={() => update({ [key]: filters[key] ? null : '1' })}
            className={`min-h-8 rounded-full border px-3 text-sm font-medium transition-colors ${
              filters[key]
                ? 'border-foreground bg-foreground text-background'
                : 'text-muted-foreground hover:text-foreground'
            }`}
          >
            {label}
          </button>
        ))}
        {data && data.hiddenByFilter > 0 && (
          <p className="text-sm text-muted-foreground" data-testid="focus-hidden">
            {f.filters.hidden(data.hiddenByFilter)} <span className="text-xs">{f.filters.hiddenHint}</span>
          </p>
        )}
      </div>

      {parsed === null && (
        <Alert variant="destructive">
          <AlertDescription>
            {f.scope.invalid}{' '}
            <Link to="/market/focus" className="underline">
              {f.scope.global}
            </Link>
          </AlertDescription>
        </Alert>
      )}
      {badRun && (
        <Alert variant="destructive">
          <AlertDescription>{f.states.runNotFound}</AlertDescription>
        </Alert>
      )}
      {valid && list.isPending && !offline && <Skeleton className="h-40 w-full" />}
      {valid && code === 'no-funnel-run' && (
        <Alert>
          <AlertDescription>{lastAttempt?.status === 'Failed' ? f.states.failed : f.states.firstRun}</AlertDescription>
        </Alert>
      )}
      {valid && code === 'run-not-found' && (
        <Alert variant="destructive">
          <AlertDescription>{f.states.runNotFound}</AlertDescription>
        </Alert>
      )}
      {valid && code === 'invalid-scope' && (
        <Alert variant="destructive">
          <AlertDescription>{f.scope.invalid}</AlertDescription>
        </Alert>
      )}
      {valid &&
        list.error &&
        !offline &&
        code !== 'no-funnel-run' &&
        code !== 'run-not-found' &&
        code !== 'invalid-scope' && <ErrorNotice error={list.error} />}
      {failedAfter && data && (
        <Alert>
          <AlertDescription>{f.states.failedWithPrevious}</AlertDescription>
        </Alert>
      )}

      {offline && (
        <section aria-label={f.states.loading} className="space-y-3">
          {stored ? (
            <>
              <Alert>
                <AlertDescription>{f.states.offline(formatDay(stored.loadedAt))}</AlertDescription>
              </Alert>
              <h2 className="text-lg font-medium">{scopeName(parseScope(stored.scope) ?? {}, t)}</h2>
              <p className="text-sm text-muted-foreground">
                {f.week.runOf(formatDay(stored.list.run.asOf))} · {f.states.loadedOn(formatDay(stored.loadedAt))}
              </p>
              <FocusRows
                list={stored.list}
                scope={parseScope(stored.scope) ?? {}}
                scopeIsGlobal={isGlobalScope(parseScope(stored.scope) ?? {})}
                caption={f.list.caption(scopeName(parseScope(stored.scope) ?? {}, t), formatDay(stored.list.run.asOf))}
              />
            </>
          ) : (
            <Alert>
              <AlertDescription>{f.states.offlineNone}</AlertDescription>
            </Alert>
          )}
        </section>
      )}

      {data && unranked && (
        <div className="space-y-1 rounded-lg border p-4" data-testid="focus-unranked">
          <p className="font-medium">{f.scope.unranked}</p>
          <p className="text-sm text-muted-foreground">
            {f.scope.unrankedHint(data.data.rankedRegions.map((region) => f.regions[region] ?? region).join(', '))}
          </p>
        </div>
      )}

      {data && !unranked && (
        <>
          <section aria-label={name} className="space-y-3">
            <div className="flex items-center gap-1.5">
              <h2 className="text-lg font-medium">{name}</h2>
              <ScoreInfo />
            </div>
            {data.items.length === 0 && data.hiddenByFilter === 0 && <p className="text-sm">{f.scope.empty}</p>}
            {data.items.length > 0 && (
              <FocusRows
                list={data}
                scope={scope}
                scopeIsGlobal={isGlobalScope(scope)}
                caption={f.list.caption(name, formatDay(data.run.asOf))}
              />
            )}
            {data.ranked < data.size && data.ranked > 0 && (
              <p className="text-sm text-muted-foreground">{f.scope.fewer(data.ranked, data.size)}</p>
            )}
          </section>
          {changes.data && (
            <MovementsPanel
              changes={changes.data}
              parameters={data.data.parameters}
              stored={isGlobalScope(scope) || usesRegionStanding(scope)}
            />
          )}
          {changes.isPending && <Skeleton className="h-20 w-full" />}
        </>
      )}

      <Notes />
    </div>
  );
}
