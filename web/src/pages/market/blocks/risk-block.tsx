import type { Basis, RiskMetrics } from '@/hooks/data/market';
import { useT } from '@/lib/i18n/use-t';
import { formatRatio, formatSignedRatio } from '@/lib/market';
import { BlockCard, Fact, FactGrid } from '@/pages/market/blocks/block-card';

const number = new Intl.NumberFormat('es-ES', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
const oneDecimal = new Intl.NumberFormat('es-ES', { maximumFractionDigits: 1 });

export function RiskBlock({
  metrics,
  basis,
  source,
  fetchedAt
}: {
  metrics: RiskMetrics | undefined;
  basis: Basis;
  source: string | null;
  fetchedAt: string | null;
}) {
  const m = useT().market;
  /** What a missing figure says: too little history is not the same as no data at all. */
  const missing = (history: RiskMetrics, needed?: number) =>
    needed && history.yearsOfHistory < needed ? m.risk.lessHistory(needed) : m.page.noData;
  const signed = (value: number | null, history: RiskMetrics, needed?: number) =>
    value === null ? missing(history, needed) : formatSignedRatio(value);

  return (
    <BlockCard
      title={m.risk.title}
      info={m.risk.info}
      source={source}
      fetchedAt={fetchedAt}
      empty={metrics ? undefined : m.risk.empty}
    >
      {metrics && (
        <>
          <p className="text-xs text-muted-foreground">
            {m.risk.summary(
              basis === 'TotalReturn' ? m.risk.withDividends : m.risk.priceOnly,
              m.risk.years(oneDecimal.format(Math.min(metrics.yearsOfHistory, 10))),
              metrics.currency ?? '',
              metrics.asOfDate.split('-').reverse().join('/')
            )}
          </p>
          <FactGrid>
            <Fact
              label={m.risk.annualised}
              value={signed(metrics.annualisedReturn10Y, metrics)}
              hint={m.risk.annualisedHint}
            />
            <Fact label={m.risk.annualised5} value={signed(metrics.annualisedReturn5Y, metrics, 5)} />
            <Fact label={m.risk.total} value={signed(metrics.totalReturn, metrics)} />
            <Fact
              label={m.risk.volatility}
              value={metrics.volatility === null ? missing(metrics) : formatRatio(metrics.volatility)}
            />
            <Fact
              label={m.risk.maxDrawdown}
              value={
                metrics.maxDrawdown === null ? missing(metrics) : formatSignedRatio(-Math.abs(metrics.maxDrawdown))
              }
            />
            <Fact
              label={m.risk.bestYear}
              value={metrics.bestYearReturn === null ? missing(metrics, 1) : formatSignedRatio(metrics.bestYearReturn)}
              hint={metrics.bestYear ? String(metrics.bestYear) : undefined}
            />
            <Fact
              label={m.risk.worstYear}
              value={
                metrics.worstYearReturn === null ? missing(metrics, 1) : formatSignedRatio(metrics.worstYearReturn)
              }
              hint={metrics.worstYear ? String(metrics.worstYear) : undefined}
            />
            <Fact label={m.risk.worst12} value={signed(metrics.worst12Months, metrics, 1)} />
            <Fact
              label={m.risk.ratio}
              value={metrics.returnRiskRatio === null ? missing(metrics) : number.format(metrics.returnRiskRatio)}
              hint={m.risk.ratioHint}
            />
            <Fact
              label={m.risk.positiveMonths}
              value={metrics.positiveMonthsPct === null ? missing(metrics) : formatRatio(metrics.positiveMonthsPct, 0)}
            />
          </FactGrid>
        </>
      )}
    </BlockCard>
  );
}
