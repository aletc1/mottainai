import { Bar, BarChart, CartesianGrid, Cell, Line, LineChart, ReferenceLine, XAxis, YAxis } from 'recharts';
import { ChartTooltip, ChartContainer } from '@/components/ui/chart';
import { ChartFigure, LegendItem } from '@/components/dashboard/chart-figure';
import { DataTable } from '@/components/dashboard/data-table';
import type { SeriesPoint } from '@/hooks/data/dashboard';
import { INCOME_COLOR, NEGATIVE_COLOR, SPENDING_COLOR } from '@/lib/colors';
import { cn } from '@/lib/utils';
import { axisFormatter, formatMoney, formatMonth, formatMonthShort } from '@/lib/format';

function summarise(series: SeriesPoint[], currency: string): string {
  const full = series.filter((point) => !point.partial);
  const base = full.length > 0 ? full : series;
  const surplus = base.filter((point) => point.income > point.spending).length;
  const peak = base.reduce((a, b) => (b.spending > a.spending ? b : a), base[0]);
  const net = base.reduce((sum, point) => sum + point.net, 0);
  const text = `Income was above spending in ${surplus} of ${base.length} months; the net over them is ${formatMoney(net, currency)}.`;
  return peak && peak.spending > 0
    ? `${text} Spending peaked in ${formatMonth(peak.month)} at ${formatMoney(peak.spending, currency)}.`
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
  const point = payload?.[0]?.payload;
  if (!active || !point) return null;
  return (
    <div className="rounded-lg border bg-background px-3 py-2 text-xs shadow-md">
      <p className="mb-1 font-medium first-letter:uppercase">
        {formatMonth(point.month)}
        {point.partial ? ' (partial)' : ''}
      </p>
      <p>Income {formatMoney(point.income, currency)}</p>
      <p>Spending {formatMoney(point.spending, currency)}</p>
      <p className={cn('font-medium', point.net < 0 && 'text-destructive')}>
        Net {point.net > 0 ? '+' : ''}
        {formatMoney(point.net, currency)} ({point.net >= 0 ? 'income above spending' : 'spending above income'})
      </p>
    </div>
  );
}

const AXIS_WIDTH = 56;
const MARGIN = { top: 8, right: 8, bottom: 0, left: 0 };

/** A dot in the colour of its line; a partial month is faded so it is not read as a full one. */
function seriesDot(color: string) {
  return function SeriesDot(props: { cx?: number; cy?: number; payload?: SeriesPoint; index?: number }) {
    const { cx, cy, payload, index } = props;
    if (cx === undefined || cy === undefined) return <g key={index} />;
    return <circle key={index} cx={cx} cy={cy} r={3.5} fill={color} fillOpacity={payload?.partial ? 0.45 : 1} />;
  };
}

/**
 * Two panels on the same months. Above, income and spending as lines, so the gap between them is what you read; below, the net of each month as a bar from
 * zero, blue when income was above spending and orange when it was below, so the sign is the side of the zero line as well as the colour (and the tooltip and
 * the table say it in numbers). Spending is plotted as a positive amount.
 */
export function MonthlyChart({ series, currency }: { series: SeriesPoint[]; currency: string }) {
  const data = series.map((point) => ({ ...point, label: formatMonthShort(point.month) }));
  const anyPartial = series.some((point) => point.partial);
  const format = axisFormatter(data.flatMap((d) => [d.income, d.spending, d.net]));

  return (
    <ChartFigure
      title="Last 12 months"
      summary={summarise(series, currency)}
      legend={
        <>
          <LegendItem color={INCOME_COLOR} label="Income" />
          <LegendItem color={SPENDING_COLOR} label="Spending" />
          <LegendItem color={INCOME_COLOR} label="Net above zero: income exceeded spending" />
          <LegendItem color={NEGATIVE_COLOR} label="Net below zero: spending exceeded income" />
          {anyPartial && <span className="text-muted-foreground">Faded marks are partial months</span>}
        </>
      }
      table={
        <DataTable
          caption={`Income, spending and net by month, in ${currency}`}
          columns={[
            { key: 'month', header: 'Month' },
            { key: 'income', header: 'Income', numeric: true },
            { key: 'spending', header: 'Spending', numeric: true },
            { key: 'net', header: 'Net', numeric: true }
          ]}
          rows={series.map((point) => ({
            month: `${formatMonth(point.month)}${point.partial ? ' (partial)' : ''}`,
            income: formatMoney(point.income, currency),
            spending: formatMoney(point.spending, currency),
            net: <span className={cn(point.net < 0 && 'text-destructive')}>{formatMoney(point.net, currency)}</span>
          }))}
        />
      }
    >
      <div className="space-y-1">
        <p className="pl-14 text-xs font-medium text-muted-foreground">Income and spending</p>
        <ChartContainer config={{}} className="aspect-auto h-48 w-full">
          <LineChart data={data} syncId="monthly" margin={{ ...MARGIN, bottom: 8 }}>
            <CartesianGrid vertical={false} strokeOpacity={0.4} />
            <XAxis dataKey="label" tickLine={false} axisLine={false} interval={0} height={0} tick={false} />
            <YAxis tickLine={false} axisLine={false} width={AXIS_WIDTH} tickFormatter={format} domain={[0, 'auto']} />
            <ChartTooltip cursor={{ strokeOpacity: 0.3 }} content={<MonthTooltip currency={currency} />} />
            <Line
              dataKey="income"
              stroke={INCOME_COLOR}
              strokeWidth={2.5}
              dot={seriesDot(INCOME_COLOR)}
              activeDot={{ r: 5 }}
              isAnimationActive={false}
            />
            <Line
              dataKey="spending"
              stroke={SPENDING_COLOR}
              strokeWidth={2.5}
              dot={seriesDot(SPENDING_COLOR)}
              activeDot={{ r: 5 }}
              isAnimationActive={false}
            />
          </LineChart>
        </ChartContainer>
        <p className="pl-14 pt-2 text-xs font-medium text-muted-foreground">Net (income minus spending)</p>
        <ChartContainer config={{}} className="aspect-auto h-40 w-full">
          <BarChart data={data} syncId="monthly" margin={MARGIN} barCategoryGap="25%">
            <CartesianGrid vertical={false} strokeOpacity={0.4} />
            <XAxis dataKey="label" tickLine={false} axisLine={false} interval={0} tickMargin={6} />
            <YAxis tickLine={false} axisLine={false} width={AXIS_WIDTH} tickFormatter={format} />
            <ReferenceLine y={0} stroke="var(--foreground)" strokeWidth={1.5} />
            <ChartTooltip cursor={{ fillOpacity: 0.08 }} content={<MonthTooltip currency={currency} />} />
            <Bar dataKey="net" radius={2} maxBarSize={28} isAnimationActive={false}>
              {data.map((point) => (
                <Cell
                  key={point.month}
                  fill={point.net >= 0 ? INCOME_COLOR : NEGATIVE_COLOR}
                  fillOpacity={point.partial ? 0.45 : 1}
                />
              ))}
            </Bar>
          </BarChart>
        </ChartContainer>
      </div>
    </ChartFigure>
  );
}
