import { Bar, CartesianGrid, Cell, ComposedChart, Line, XAxis, YAxis } from 'recharts';
import { ChartTooltip, ChartContainer } from '@/components/ui/chart';
import { ChartFigure, LegendItem } from '@/components/dashboard/chart-figure';
import { DataTable } from '@/components/dashboard/data-table';
import type { SeriesPoint } from '@/hooks/data/dashboard';
import { INCOME_COLOR, SPENDING_COLOR } from '@/lib/colors';
import { axisFormatter, formatMoney, formatMonth, formatMonthShort } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';
import type { Messages } from '@/lib/i18n/messages/types';

function summarise(t: Messages['home']['monthly'], series: SeriesPoint[], currency: string): string {
  const full = series.filter((point) => !point.partial);
  const base = full.length > 0 ? full : series;
  const surplus = base.filter((point) => point.income > point.spending).length;
  const peak = base.reduce((a, b) => (b.spending > a.spending ? b : a), base[0]);
  const text = t.incomeAbove(surplus, base.length);
  return peak && peak.spending > 0
    ? `${text} ${t.peak(formatMonth(peak.month), formatMoney(peak.spending, currency))}`
    : text;
}

function MonthTooltip({
  active,
  payload,
  currency
}: {
  active?: boolean;
  payload?: { payload: SeriesPoint }[];
  currency: string;
}) {
  const t = useT().home.monthly;
  const point = payload?.[0]?.payload;
  if (!active || !point) return null;
  return (
    <div className="rounded-lg border bg-background px-3 py-2 text-xs shadow-md">
      <p className="mb-1 font-medium first-letter:uppercase">
        {formatMonth(point.month)}
        {point.partial ? t.partial : ''}
      </p>
      <p>
        {t.income} {formatMoney(point.income, currency)}
      </p>
      <p>
        {t.spending} {formatMoney(point.spending, currency)}
      </p>
      <p>
        {t.net} {formatMoney(point.net, currency)}
      </p>
    </div>
  );
}

/** Income against spending for the last twelve months, with the net as a line. Spending is plotted as a positive amount. */
export function MonthlyChart({ series, currency }: { series: SeriesPoint[]; currency: string }) {
  const t = useT().home.monthly;
  const data = series.map((point) => ({ ...point, label: formatMonthShort(point.month) }));
  const anyPartial = series.some((point) => point.partial);

  return (
    <ChartFigure
      title={t.title}
      summary={summarise(t, series, currency)}
      legend={
        <>
          <LegendItem color={INCOME_COLOR} label={t.income} />
          <LegendItem color={SPENDING_COLOR} label={t.spending} />
          <LegendItem color="var(--foreground)" label={t.net} />
          {anyPartial && <span className="text-muted-foreground">{t.fadedBars}</span>}
        </>
      }
      table={
        <DataTable
          caption={t.caption(currency)}
          columns={[
            { key: 'month', header: t.month },
            { key: 'income', header: t.income, numeric: true },
            { key: 'spending', header: t.spending, numeric: true },
            { key: 'net', header: t.net, numeric: true }
          ]}
          rows={series.map((point) => ({
            month: `${formatMonth(point.month)}${point.partial ? t.partial : ''}`,
            income: formatMoney(point.income, currency),
            spending: formatMoney(point.spending, currency),
            net: formatMoney(point.net, currency)
          }))}
        />
      }
    >
      <ChartContainer config={{}} className="aspect-auto h-64 w-full">
        <ComposedChart data={data} margin={{ top: 8, right: 4, bottom: 0, left: 0 }} barGap={2} barCategoryGap="20%">
          <CartesianGrid vertical={false} strokeOpacity={0.4} />
          <XAxis dataKey="label" tickLine={false} axisLine={false} interval={0} tickMargin={6} />
          <YAxis
            tickLine={false}
            axisLine={false}
            width={44}
            tickFormatter={axisFormatter(data.flatMap((d) => [d.income, d.spending, d.net]))}
          />
          <ChartTooltip cursor={{ fillOpacity: 0.08 }} content={<MonthTooltip currency={currency} />} />
          <Bar dataKey="income" fill={INCOME_COLOR} radius={[4, 4, 0, 0]} maxBarSize={24} isAnimationActive={false}>
            {data.map((point) => (
              <Cell key={point.month} fillOpacity={point.partial ? 0.45 : 1} />
            ))}
          </Bar>
          <Bar dataKey="spending" fill={SPENDING_COLOR} radius={[4, 4, 0, 0]} maxBarSize={24} isAnimationActive={false}>
            {data.map((point) => (
              <Cell key={point.month} fillOpacity={point.partial ? 0.45 : 1} />
            ))}
          </Bar>
          <Line
            dataKey="net"
            stroke="var(--foreground)"
            strokeWidth={2}
            dot={{ r: 3, strokeWidth: 2, stroke: 'var(--background)' }}
            isAnimationActive={false}
          />
        </ComposedChart>
      </ChartContainer>
    </ChartFigure>
  );
}
