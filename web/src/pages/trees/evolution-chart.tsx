import { Bar, CartesianGrid, Cell, ComposedChart, Line, XAxis, YAxis } from 'recharts';
import { ChartContainer, ChartTooltip } from '@/components/ui/chart';
import { ChartFigure, LegendItem } from '@/components/dashboard/chart-figure';
import { axisFormatter, formatMoney, formatMonthShort } from '@/lib/format';
import type { Evolution } from '@/lib/evolution';
import { useT } from '@/lib/i18n/use-t';

interface Datum {
  label: string;
  period: string;
  partial: boolean;
  total: number;
  [part: string]: number | string | boolean;
}

function EvolutionTooltip({
  active,
  payload,
  evolution
}: {
  active?: boolean;
  payload?: { payload: Datum }[];
  evolution: Evolution;
}) {
  const t = useT().trees.chart;
  const datum = payload?.[0]?.payload;
  if (!active || !datum || !evolution.currency) return null;
  const money = (value: number) => formatMoney(value, evolution.currency!);
  return (
    <div className="rounded-lg border bg-background px-3 py-2 text-xs shadow-md">
      <p className="mb-1 font-medium">
        {datum.period}
        {datum.partial ? t.partialSuffix : ''}
      </p>
      {evolution.series.map((s) => (
        <p key={s.key}>
          {s.name}: {money(Number(datum[s.key]))}
        </p>
      ))}
      <p className="mt-1 font-medium">
        {t.total}: {money(datum.total)}
      </p>
    </div>
  );
}

/** The parts of a node over time as stacked bars with the total as a line; a partial period is faded and starred. The table below the chart has the same numbers. */
export function EvolutionChart({
  evolution,
  colors,
  title,
  summary,
  yearly
}: {
  evolution: Evolution;
  colors: Map<string, string>;
  title: string;
  summary: string;
  yearly: boolean;
}) {
  const t = useT().trees.chart;
  const data: Datum[] = evolution.rows.map((row) => ({
    label: yearly
      ? `${row.period}${row.partial ? '*' : ''}`
      : `${formatMonthShort(row.period)} ${row.period.slice(2, 4)}${row.partial ? '*' : ''}`,
    period: row.period,
    partial: row.partial,
    total: row.total,
    ...row.parts
  }));
  const colorOf = (nodeId: string | null) => (nodeId && colors.get(nodeId)) || 'var(--muted-foreground)';
  const hasBreakdown = evolution.series.length > 1 || evolution.series.some((s) => s.role !== 'Self');

  return (
    <ChartFigure
      title={title}
      summary={summary}
      legend={
        <>
          {hasBreakdown &&
            evolution.series.map((s) => (
              <LegendItem
                key={s.key}
                color={colorOf(s.nodeId)}
                label={s.role === 'Self' ? t.directlyOn(s.name) : s.name || t.uncategorised}
              />
            ))}
          <LegendItem color="var(--foreground)" label={t.total} />
          {evolution.rows.some((r) => r.partial) && <span className="text-muted-foreground">{t.partialLegend}</span>}
        </>
      }
    >
      <ChartContainer config={{}} className="aspect-auto h-72 w-full">
        <ComposedChart data={data} margin={{ top: 8, right: 4, bottom: 0, left: 0 }} barCategoryGap="20%">
          <CartesianGrid vertical={false} strokeOpacity={0.4} />
          <XAxis
            dataKey="label"
            tickLine={false}
            axisLine={false}
            tickMargin={6}
            interval="preserveStartEnd"
            minTickGap={12}
          />
          <YAxis
            tickLine={false}
            axisLine={false}
            width={44}
            tickFormatter={axisFormatter(
              data.flatMap((d) => [d.total, ...evolution.series.map((s) => Number(d[s.key]))])
            )}
          />
          <ChartTooltip cursor={{ fillOpacity: 0.08 }} content={<EvolutionTooltip evolution={evolution} />} />
          {evolution.series.map((s, i) => (
            <Bar
              key={s.key}
              dataKey={s.key}
              stackId="parts"
              fill={colorOf(s.nodeId)}
              stroke="var(--background)"
              strokeWidth={1}
              maxBarSize={40}
              radius={i === evolution.series.length - 1 ? [4, 4, 0, 0] : 0}
              isAnimationActive={false}
            >
              {data.map((d) => (
                <Cell key={d.period} fillOpacity={d.partial ? 0.45 : 1} />
              ))}
            </Bar>
          ))}
          <Line
            dataKey="total"
            stroke="var(--foreground)"
            strokeWidth={2}
            dot={{ r: 3.5, fill: 'var(--foreground)', stroke: 'var(--foreground)' }}
            activeDot={{ r: 5, fill: 'var(--foreground)', stroke: 'var(--background)', strokeWidth: 2 }}
            isAnimationActive={false}
          />
        </ComposedChart>
      </ChartContainer>
    </ChartFigure>
  );
}
