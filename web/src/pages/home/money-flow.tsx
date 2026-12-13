import { Link } from 'react-router';
import { Bar, BarChart, CartesianGrid, Cell, ReferenceLine, XAxis, YAxis } from 'recharts';
import { ChartFigure, LegendItem } from '@/components/dashboard/chart-figure';
import { DataTable } from '@/components/dashboard/data-table';
import { ChartContainer, ChartTooltip } from '@/components/ui/chart';
import type { CurrencyMoneyFlow, MoneyFlowLine } from '@/hooks/data/dashboard';
import { movementsLink, useDashboardFilters } from '@/hooks/use-dashboard-filters';
import { INCOME_COLOR, NEGATIVE_COLOR, SPENDING_COLOR } from '@/lib/colors';
import { axisFormatter, formatMoney } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';
import { toSteps, type FlowStep } from '@/lib/money-flow';
import { cn } from '@/lib/utils';

const TOTAL_COLOR = 'var(--foreground)';
const ROW_HEIGHT = 34;

function colorOf(step: FlowStep): string {
  if (step.direction === 'total') return step.line.amount < 0 ? NEGATIVE_COLOR : TOTAL_COLOR;
  return step.direction === 'in' ? INCOME_COLOR : SPENDING_COLOR;
}

function FlowTooltip({
  active,
  payload,
  currency,
  balanceAfter
}: {
  active?: boolean;
  payload?: { payload: { label: string; amount: number; balance: number } }[];
  currency: string;
  balanceAfter: (balance: string) => string;
}) {
  const point = payload?.[0]?.payload;
  if (!active || !point) return null;
  return (
    <div className="rounded-lg border bg-background px-3 py-2 text-xs shadow-md">
      <p className="font-medium">{point.label}</p>
      <p className="tabular-nums">
        {point.amount > 0 ? '+' : ''}
        {formatMoney(point.amount, currency)}
      </p>
      <p className="text-muted-foreground tabular-nums">{balanceAfter(formatMoney(point.balance, currency))}</p>
    </div>
  );
}

/**
 * From income to the change in cash, step by step: income, spending, what is left of them, then what went into savings and investments, through loans and other
 * transfer categories and between the family's own accounts. The last bar is the signed sum of every booked movement of the period. The figures come from the
 * server and are shown here as they are; the table beside the chart is the same numbers, with a link to the movements behind each step.
 */
export function MoneyFlow({ flow }: { flow: CurrencyMoneyFlow }) {
  const t = useT().home.moneyFlow;
  const { period, holder, search } = useDashboardFilters();
  const { currency } = flow;
  const steps = toSteps(flow.lines);
  // Savings and transfer lines are named after their node; the fixed steps are named here, in the language of the moment.
  const fixed = {
    Income: t.income,
    Spending: t.spending,
    Net: t.net,
    OwnAccounts: t.ownAccounts,
    Change: t.change
  } as const;
  const labelOf = (line: MoneyFlowLine) =>
    line.name ?? (line.kind in fixed ? fixed[line.kind as keyof typeof fixed] : '');
  const amountOf = (kind: MoneyFlowLine['kind']) => flow.lines.find((l) => l.kind === kind)?.amount ?? 0;
  const data = steps.map((step) => ({
    label: labelOf(step.line),
    amount: step.line.amount,
    // What is left after the step (a total is its own figure): shown apart, so every bar can be read from zero.
    balance: step.balance,
    range: [Math.min(0, step.line.amount), Math.max(0, step.line.amount)]
  }));
  const format = axisFormatter(steps.flatMap((s) => [0, s.line.amount]));
  const own = amountOf('OwnAccounts');

  function linkOf(line: MoneyFlowLine): string | null {
    switch (line.kind) {
      case 'Income':
        return `/explore${search}${search ? '&' : '?'}dir=income`;
      case 'Spending':
        return `/explore${search}`;
      case 'Saving':
      case 'Transfer':
        return line.nodeId ? movementsLink(period, holder, { categoryId: line.nodeId }) : null;
      case 'OwnAccounts':
        return movementsLink(period, holder, { movementType: 'InternalTransfer' });
      default:
        return null;
    }
  }

  return (
    <div className="space-y-3">
      <ChartFigure
        title={t.title}
        summary={t.summary(formatMoney(amountOf('Net'), currency), formatMoney(amountOf('Change'), currency))}
        legend={
          <>
            <LegendItem color={INCOME_COLOR} label={t.moneyIn} />
            <LegendItem color={SPENDING_COLOR} label={t.moneyOut} />
            <LegendItem color={TOTAL_COLOR} label={t.subtotal} />
            <LegendItem color={NEGATIVE_COLOR} label={t.totalBelowZero} />
          </>
        }
      >
        <ChartContainer config={{}} className="aspect-auto w-full" style={{ height: steps.length * ROW_HEIGHT + 32 }}>
          <BarChart
            data={data}
            layout="vertical"
            margin={{ top: 4, right: 16, bottom: 0, left: 0 }}
            barCategoryGap="22%"
          >
            <CartesianGrid horizontal={false} strokeOpacity={0.4} />
            <XAxis type="number" tickFormatter={format} tickLine={false} axisLine={false} />
            <YAxis
              type="category"
              dataKey="label"
              width={132}
              interval={0}
              tickLine={false}
              axisLine={false}
              tickFormatter={(value: string) => (value.length > 21 ? `${value.slice(0, 20)}…` : value)}
            />
            <ReferenceLine x={0} stroke="var(--foreground)" strokeWidth={1.5} />
            <ChartTooltip
              cursor={{ fillOpacity: 0.08 }}
              content={<FlowTooltip currency={currency} balanceAfter={t.balanceAfter} />}
            />
            <Bar dataKey="range" radius={2} maxBarSize={22} isAnimationActive={false}>
              {steps.map((step, index) => (
                <Cell key={`${step.line.kind}-${step.line.nodeId ?? index}`} fill={colorOf(step)} />
              ))}
            </Bar>
          </BarChart>
        </ChartContainer>
      </ChartFigure>

      <DataTable
        caption={t.caption(currency)}
        columns={[
          { key: 'step', header: t.step },
          { key: 'amount', header: t.amount, numeric: true },
          { key: 'balance', header: t.balance, numeric: true },
          { key: 'count', header: t.movements, numeric: true }
        ]}
        rows={flow.lines.map((line, index) => {
          const to = linkOf(line);
          const total = line.kind === 'Net' || line.kind === 'Change';
          return {
            step: (
              <span className={cn(total && 'font-medium')}>
                {total ? '= ' : ''}
                {to ? (
                  <Link to={to} className="underline underline-offset-4">
                    {labelOf(line)}
                  </Link>
                ) : (
                  labelOf(line)
                )}
                {line.kind === 'Net' && <span className="ml-2 text-xs text-muted-foreground">{t.netHint}</span>}
              </span>
            ),
            amount: (
              <span
                className={cn('tabular-nums', total && 'font-medium', line.amount < 0 && total && 'text-destructive')}
              >
                {line.amount > 0 && line.kind !== 'Income' ? '+' : ''}
                {formatMoney(line.amount, currency)}
              </span>
            ),
            balance: (
              <span className={cn('tabular-nums', steps[index].balance < 0 && 'text-destructive')}>
                {formatMoney(steps[index].balance, currency)}
              </span>
            ),
            count: line.count > 0 ? line.count : ''
          };
        })}
      />
      <p className="text-xs text-muted-foreground">{t.readNote}</p>
      {Math.abs(own) >= 0.01 && <p className="text-xs text-muted-foreground">{t.ownAccountsNote}</p>}
    </div>
  );
}
