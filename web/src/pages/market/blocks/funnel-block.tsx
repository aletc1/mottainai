import { Info } from 'lucide-react';
import { useId, useState } from 'react';
import { Link } from 'react-router';
import { CartesianGrid, Line, LineChart, XAxis, YAxis } from 'recharts';
import { ChartFigure } from '@/components/dashboard/chart-figure';
import { DataTable } from '@/components/dashboard/data-table';
import { Skeleton } from '@/components/ui/skeleton';
import { ChartContainer, ChartTooltip } from '@/components/ui/chart';
import { ApiError } from '@/hooks/core';
import {
  useFunnelRuns,
  useInstrumentFunnel,
  type FocusRange,
  type FunnelRatios,
  type InstrumentFunnel
} from '@/hooks/data/market-focus';
import { seriesVar } from '@/lib/colors';
import { formatDay } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';
import { formatRatio, formatSignedRatio, sourceName } from '@/lib/market';
import { BlockCard } from '@/pages/market/blocks/block-card';
import { quotedText } from '@/pages/market/focus/quoted-text';
import { stageName, stoppedSentence } from '@/pages/market/focus/reasons';
import { ValuationBar } from '@/pages/market/focus/valuation-bar';

const COUNT = new Intl.NumberFormat('es-ES', { useGrouping: 'always' });
const TIMES = new Intl.NumberFormat('es-ES', { maximumFractionDigits: 1 });
const PCT = new Intl.NumberFormat('es-ES', { maximumFractionDigits: 0 });

/** Which figures of the run's inputs each ratio is made from, and how it is written. */
const RATIOS: { key: keyof FunnelRatios & string; figures: string[]; kind: 'percent' | 'times' }[] = [
  { key: 'quality', figures: ['operatingIncome', 'totalAssets'], kind: 'percent' },
  { key: 'fcfYield', figures: ['freeCashFlow'], kind: 'percent' },
  { key: 'evEbitda', figures: ['ebitda', 'netDebt'], kind: 'times' },
  { key: 'netDebtEbitda', figures: ['netDebt', 'ebitda'], kind: 'times' },
  { key: 'shareGrowth', figures: ['sharesLatest'], kind: 'percent' },
  { key: 'pe', figures: ['eps'], kind: 'times' }
];

/** The figure of the run's inputs each "data missing" rule looks for. */
const DATA_FIGURE: Record<string, string> = {
  'free-cash-flow': 'freeCashFlow',
  ebitda: 'ebitda',
  'net-debt': 'netDebt',
  'operating-income': 'operatingIncome',
  'total-assets': 'totalAssets',
  shares: 'sharesLatest'
};

function rangeOf(funnel: InstrumentFunnel): FocusRange | null {
  const v = funnel.valuation;
  if (!v || v.reason !== null || !v.pessimistic || !v.base || !v.optimistic) return null;
  return {
    pessimistic: v.pessimistic.value,
    base: v.base.value,
    optimistic: v.optimistic.value,
    price: v.price,
    currency: v.currency
  };
}

function Standing({ funnel, scored }: { funnel: InstrumentFunnel; scored: number | undefined }) {
  const t = useT();
  const f = t.market.focus.block;
  const q = quotedText(funnel.data.parameters);
  const regionName = funnel.region ? (t.market.focus.regions[funnel.region] ?? funnel.region) : '';
  const lines = [
    funnel.global?.inFocus && funnel.global.since
      ? f.inFocusGlobal(formatDay(funnel.global.since), f.weeks(funnel.global.consecutiveRuns))
      : null,
    funnel.inRegion?.inFocus && funnel.inRegion.since
      ? f.inFocusRegion(regionName, formatDay(funnel.inRegion.since), f.weeks(funnel.inRegion.consecutiveRuns))
      : null
  ].filter((line): line is string => line !== null);

  // When a figure is missing, say where it was looked for: the source of that figure in the run's inputs, if they were kept.
  const missing =
    funnel.reason === 'Data' && funnel.failedRule
      ? funnel.metrics?.figures[DATA_FIGURE[funnel.failedRule] ?? '']
      : undefined;

  if (funnel.stage < 5 || funnel.globalRank === null) {
    return (
      <div className="space-y-1">
        <p className="font-medium">{f.notRanked(stoppedSentence(funnel.reason, funnel.failedRule, q, t))}</p>
        <p className="text-sm text-muted-foreground">{f.stoppedAt(stageName(funnel.stage, t))}</p>
        {missing?.source && (
          <p className="text-sm text-muted-foreground">{f.dataSource(sourceName(missing.source, t))}</p>
        )}
      </div>
    );
  }
  return (
    <div className="space-y-1">
      <p className="font-medium">
        {scored ? f.rankOf(funnel.globalRank, COUNT.format(scored)) : f.rankNoTotal(funnel.globalRank)}
        {lines.map((line) => ` · ${line}`).join('')}
      </p>
      {lines.length === 0 && <p className="text-sm text-muted-foreground">{f.notInFocus}</p>}
      {funnel.global && funnel.global.timesEntered > 0 && (
        <p className="text-sm text-muted-foreground">{f.timesEntered(funnel.global.timesEntered)}</p>
      )}
    </div>
  );
}

function Why({ funnel }: { funnel: InstrumentFunnel }) {
  const t = useT();
  const f = t.market.focus.block;
  const r = funnel.ratios;
  const peers = r.peerLevel === 'all' ? f.peersAll : f.peersSector;
  const sentences = [
    r.qualityPct === null ? null : f.quality(PCT.format(r.qualityPct), peers),
    r.fcfYieldPct === null ? null : f.fcfYield(PCT.format(r.fcfYieldPct), peers),
    r.evEbitdaPct === null ? null : f.evEbitda(PCT.format(r.evEbitdaPct), peers)
  ].filter((sentence): sentence is string => sentence !== null);
  const rows = RATIOS.filter((ratio) => r[ratio.key] !== null && r[ratio.key] !== undefined);
  if (sentences.length === 0 && rows.length === 0) return null;

  const detail = (figures: string[]) => {
    const present = figures.map((key) => funnel.metrics?.figures[key]).filter((figure) => figure !== undefined);
    const first = present[0];
    const bases = [
      ...new Set(
        present.map((figure) => figure.basis).filter((basis): basis is string => !!basis && basis !== 'reported')
      )
    ];
    const line = first
      ? f.figureLine(
          first.fiscalYear ? String(first.fiscalYear) : '',
          first.currency ?? '',
          sourceName(first.source, t)
        )
      : '';
    return [line, ...bases.map((basis) => f.bases[basis] ?? basis)].filter(Boolean).join(' · ') || '—';
  };

  return (
    <section className="space-y-2" aria-labelledby="funnel-why">
      <h3 id="funnel-why" className="text-base font-medium">
        {f.why}
      </h3>
      <ul className="list-disc space-y-1 pl-5 text-sm">
        {sentences.map((sentence) => (
          <li key={sentence}>{sentence}</li>
        ))}
      </ul>
      {r.peerLevel === 'all' && <p className="text-xs text-muted-foreground">{f.peersAllNote}</p>}
      {rows.length > 0 && (
        <DataTable
          scrollable
          caption={f.ratiosCaption}
          columns={[
            { key: 'ratio', header: f.ratio },
            { key: 'value', header: f.value, numeric: true },
            { key: 'detail', header: f.detail }
          ]}
          rows={rows.map((ratio) => {
            const value = r[ratio.key] as number;
            return {
              ratio: f.ratioNames[ratio.key],
              value: ratio.kind === 'percent' ? formatRatio(value, 1) : `${TIMES.format(value)}×`,
              detail: detail(ratio.figures)
            };
          })}
        />
      )}
    </section>
  );
}

function Valuation({ funnel }: { funnel: InstrumentFunnel }) {
  const t = useT();
  const f = t.market.focus.block;
  const q = quotedText(funnel.data.parameters);
  const [open, setOpen] = useState(false);
  const infoId = useId();
  const v = funnel.valuation;
  const range = rangeOf(funnel);
  const reasons = t.market.focus.bar.reasons;
  const reasonEntry = v?.reason ?? (v ? null : 'stopped-before-valuation');
  const reason = reasonEntry && Object.hasOwn(reasons, reasonEntry) ? reasons[reasonEntry] : null;

  return (
    <section className="space-y-2" aria-labelledby="funnel-range">
      <div className="flex items-center gap-1.5">
        <h3 id="funnel-range" className="text-base font-medium">
          {f.range}
        </h3>
        <button
          type="button"
          aria-expanded={open}
          aria-controls={infoId}
          aria-label={f.rangeInfoLabel}
          onClick={() => setOpen((value) => !value)}
          className="rounded-full p-1 text-muted-foreground hover:text-foreground focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none"
        >
          <Info className="size-4" aria-hidden="true" />
        </button>
      </div>
      {open && (
        <p id={infoId} className="rounded-lg bg-muted px-3 py-2 text-sm">
          {f.rangeInfo(q)}
        </p>
      )}
      {range ? (
        <div className="space-y-2">
          <ValuationBar range={range} size="full" />
          {v?.impliedReturn !== null && v?.impliedReturn !== undefined && (
            <p className="text-sm">{f.implied(formatSignedRatio(v.impliedReturn))}</p>
          )}
          {v?.peSource && <p className="text-sm text-muted-foreground">{f.peSource[v.peSource]}</p>}
          <p className="text-xs text-muted-foreground">{f.currencyNote(range.currency)}</p>
        </div>
      ) : (
        <p className="text-sm text-muted-foreground">
          {f.noRange}
          {reason ? `: ${typeof reason === 'function' ? reason(q) : reason}` : ''}
        </p>
      )}
      <p className="text-xs text-muted-foreground">{f.rangeNote}</p>
    </section>
  );
}

function Path({ funnel }: { funnel: InstrumentFunnel }) {
  const t = useT();
  const f = t.market.focus.block;
  const points = [...funnel.history]
    .reverse()
    .map((step) => ({ at: step.asOf, rank: step.stage === 5 ? step.globalRank : null }));
  const ranked = points.filter((point): point is { at: string; rank: number } => point.rank !== null);
  if (ranked.length === 0) {
    return (
      <section className="space-y-1" aria-labelledby="funnel-path">
        <h3 id="funnel-path" className="text-base font-medium">
          {f.path}
        </h3>
        <p className="text-sm text-muted-foreground">{f.pathNone}</p>
      </section>
    );
  }
  const best = Math.min(...ranked.map((point) => point.rank));
  const worst = Math.max(...ranked.map((point) => point.rank));
  return (
    <section className="space-y-2" aria-labelledby="funnel-path">
      <h3 id="funnel-path" className="text-base font-medium">
        {f.path}
      </h3>
      <p className="text-xs text-muted-foreground">{f.pathNote}</p>
      <ChartFigure
        title={f.pathTitle}
        summary={f.pathSummary(ranked.length, best, worst)}
        table={
          <DataTable
            scrollable
            caption={f.pathTable}
            columns={[
              { key: 'at', header: f.pathDate },
              { key: 'rank', header: f.pathRank, numeric: true }
            ]}
            rows={points.map((point) => ({ at: formatDay(point.at), rank: point.rank ?? f.pathNoRank }))}
          />
        }
      >
        <ChartContainer config={{}} className="aspect-auto h-48 w-full">
          <LineChart data={points} margin={{ top: 8, right: 8, bottom: 0, left: 0 }}>
            <CartesianGrid vertical={false} strokeOpacity={0.4} />
            <XAxis
              dataKey="at"
              tickLine={false}
              axisLine={false}
              tickMargin={6}
              minTickGap={32}
              tickFormatter={(value: string) => formatDay(value)}
            />
            <YAxis
              reversed
              tickLine={false}
              axisLine={false}
              width={40}
              allowDecimals={false}
              domain={[1, 'dataMax']}
            />
            <ChartTooltip
              content={({ active, payload }) => {
                const point = payload?.[0]?.payload as { at: string; rank: number | null } | undefined;
                if (!active || !point) return null;
                return (
                  <div className="rounded-lg border bg-background px-2.5 py-1.5 text-xs shadow-sm">
                    {formatDay(point.at)} · {point.rank ?? f.pathNoRank}
                  </div>
                );
              }}
            />
            <Line
              dataKey="rank"
              stroke={seriesVar(0)}
              strokeWidth={2}
              connectNulls={false}
              isAnimationActive={false}
              dot={{ r: 3, fill: seriesVar(0), stroke: seriesVar(0) }}
              activeDot={{ r: 5, fill: seriesVar(0), stroke: seriesVar(0) }}
            />
          </LineChart>
        </ChartContainer>
      </ChartFigure>
    </section>
  );
}

/**
 * "Funnel and fundamentals" (INV-8): where a stock stands in this week's screen and why, its valuation range and its path through the latest runs. General information from fixed rules: it never says
 * what to do, and a stock the screen does not rank says why in words.
 */
export function FunnelBlock({ instrumentKey }: { instrumentKey: string }) {
  const t = useT();
  const f = t.market.focus.block;
  const funnel = useInstrumentFunnel(instrumentKey, true);
  const runs = useFunnelRuns();

  if (funnel.isPending) return <Skeleton className="h-40 w-full" />;
  if (funnel.error || !funnel.data) {
    const code = funnel.error instanceof ApiError ? funnel.error.code : undefined;
    const message =
      code === 'region-not-ranked'
        ? `${f.unranked} ${f.unrankedHint}`
        : code === 'not-evaluated'
          ? f.notEvaluated
          : code === 'no-funnel-run'
            ? t.market.focus.states.firstRun
            : f.failed;
    return <BlockCard title={f.title} info={f.info} empty={message} />;
  }

  const data = funnel.data;
  const scored = runs.data?.runs.find((run) => run.id === data.run.id)?.scored;
  return (
    <BlockCard title={f.title} info={f.info} sourceText={f.source(formatDay(data.run.asOf), data.run.paramsVersion)}>
      <Standing funnel={data} scored={scored} />
      <Why funnel={data} />
      <Valuation funnel={data} />
      <Path funnel={data} />
      <Link to="/market/focus" className="inline-block text-sm underline">
        {f.seeList}
      </Link>
    </BlockCard>
  );
}
