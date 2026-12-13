import { KpiCard, type KpiProps } from '@/pages/home/kpi-card';
import type { CurrencyOverview } from '@/hooks/data/dashboard';
import { changeRatio } from '@/lib/cashflow';
import { formatMoney, formatPercent } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';

/** Income, spending, net savings and savings rate for one currency, each against last year and against the usual. */
export function KpiGrid({
  overview,
  inProgress,
  coverage
}: {
  overview: CurrencyOverview;
  inProgress: boolean;
  coverage?: KpiProps['coverage'];
}) {
  const t = useT().home.kpi;
  const { currency, period, lastYear, average } = overview;
  const money = (value: number) => formatMoney(value, currency);
  const yearLabel = inProgress ? t.vsSameDays : t.vsSamePeriod;

  function moneyKpi(label: string, pick: (flow: typeof period) => number): KpiProps {
    const current = pick(period);
    // While the period runs the usual is scaled to the days gone by, so a half month is read against half a typical one.
    const reference = inProgress && average?.toDate ? pick(average.toDate) : average ? pick(average.value) : null;
    return {
      label,
      value: money(current),
      lastYear: lastYear && !lastYear.partial ? changeRatio(current, pick(lastYear.value)) : null,
      lastYearLabel: yearLabel,
      lastYearPartial: lastYear?.partial === true,
      coverage,
      average: {
        ratio: changeRatio(current, reference),
        label:
          reference === null
            ? t.vsUsual('')
            : inProgress && average?.toDate
              ? t.vsUsualToDate(money(reference))
              : t.vsUsual(money(reference))
      }
    };
  }

  const savingsRate: KpiProps = {
    label: t.savingsRate,
    value: period.savingsRate === null ? '—' : formatPercent(period.savingsRate),
    lastYear:
      lastYear && !lastYear.partial && period.savingsRate !== null && lastYear.value.savingsRate !== null
        ? period.savingsRate - lastYear.value.savingsRate
        : null,
    lastYearLabel: t.points(yearLabel),
    lastYearPartial: lastYear?.partial === true,
    coverage,
    average: {
      ratio:
        period.savingsRate !== null && average?.value.savingsRate != null
          ? period.savingsRate - average.value.savingsRate
          : null,
      label: t.vsAveragePoints
    }
  };

  return (
    <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
      <KpiCard {...moneyKpi(t.income, (f) => f.income)} />
      <KpiCard {...moneyKpi(t.spending, (f) => f.spending)} />
      <KpiCard {...moneyKpi(t.netSavings, (f) => f.net)} />
      <KpiCard {...savingsRate} />
    </div>
  );
}
