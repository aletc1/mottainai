import { KpiCard, type KpiProps } from '@/pages/home/kpi-card';
import type { CurrencyOverview } from '@/hooks/data/dashboard';
import { changeRatio, progress } from '@/lib/cashflow';
import { formatMoney, formatPercent } from '@/lib/format';

/** Income, spending, net savings and savings rate for one currency, each against last year and against the usual. */
export function KpiGrid({ overview, inProgress }: { overview: CurrencyOverview; inProgress: boolean }) {
  const { currency, period, lastYear, average } = overview;
  const money = (value: number) => formatMoney(value, currency);
  const yearLabel = inProgress ? 'vs the same days last year' : 'vs the same period last year';

  function moneyKpi(label: string, pick: (flow: typeof period) => number, showProgress: boolean): KpiProps {
    const current = pick(period);
    const typical = average ? pick(average.value) : null;
    const ratio = progress(current, typical);
    return {
      label,
      value: money(current),
      lastYear: lastYear && !lastYear.partial ? changeRatio(current, pick(lastYear.value)) : null,
      lastYearLabel: yearLabel,
      lastYearPartial: lastYear?.partial === true,
      average:
        inProgress && showProgress && ratio !== null && typical !== null
          ? { kind: 'progress', ratio, typical: money(typical) }
          : inProgress && !showProgress
            ? // To-date net against a whole typical period would always read as a fall.
              { kind: 'none' }
            : {
                kind: 'change',
                ratio: changeRatio(current, typical),
                label: average ? `vs the ${average.monthsUsed}-month average` : 'vs the average'
              }
    };
  }

  const savingsRate: KpiProps = {
    label: 'Savings rate',
    value: period.savingsRate === null ? '—' : formatPercent(period.savingsRate),
    lastYear:
      lastYear && !lastYear.partial && period.savingsRate !== null && lastYear.value.savingsRate !== null
        ? period.savingsRate - lastYear.value.savingsRate
        : null,
    lastYearLabel: `${yearLabel} (points)`,
    lastYearPartial: lastYear?.partial === true,
    average: {
      kind: 'change',
      ratio:
        period.savingsRate !== null && average?.value.savingsRate != null
          ? period.savingsRate - average.value.savingsRate
          : null,
      label: 'vs the average (points)'
    }
  };

  return (
    <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
      <KpiCard {...moneyKpi('Income', (f) => f.income, true)} />
      <KpiCard {...moneyKpi('Spending', (f) => f.spending, true)} />
      <KpiCard {...moneyKpi('Net savings', (f) => f.net, false)} />
      <KpiCard {...savingsRate} />
    </div>
  );
}
