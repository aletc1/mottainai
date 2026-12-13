import type { Basis, RiskMetrics } from '@/hooks/data/market';
import { formatRatio, formatSignedRatio } from '@/lib/market';
import { BlockCard, Fact, FactGrid } from '@/pages/market/blocks/block-card';

const number = new Intl.NumberFormat('es-ES', { minimumFractionDigits: 2, maximumFractionDigits: 2 });

function years(value: number) {
  return `${new Intl.NumberFormat('es-ES', { maximumFractionDigits: 1 }).format(value)} años`;
}

/** What a missing figure says: too little history is not the same as no data at all. */
function missing(metrics: RiskMetrics, needed?: number) {
  return needed && metrics.yearsOfHistory < needed ? `Sin datos: menos de ${needed} años de histórico` : 'Sin datos';
}

function signed(value: number | null, metrics: RiskMetrics, needed?: number) {
  return value === null ? missing(metrics, needed) : formatSignedRatio(value);
}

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
  return (
    <BlockCard
      title="Rentabilidad y riesgo"
      info="Qué ha rendido el activo en el pasado y cuánto ha oscilado por el camino. Se calcula con el histórico diario de precios; es el pasado, no una previsión."
      source={source}
      fetchedAt={fetchedAt}
      empty={
        metrics
          ? undefined
          : 'Sin datos: todavía no hay histórico suficiente para calcular la rentabilidad y el riesgo.'
      }
    >
      {metrics && (
        <>
          <p className="text-xs text-muted-foreground">
            {basis === 'TotalReturn' ? 'Con dividendos reinvertidos' : 'Solo precio, sin dividendos'}. Cifras de los
            últimos {years(Math.min(metrics.yearsOfHistory, 10))} (hasta 10)
            {metrics.currency ? `, en ${metrics.currency}` : ''}. Calculado el{' '}
            {metrics.asOfDate.split('-').reverse().join('/')}.
          </p>
          <FactGrid>
            <Fact
              label="Rentabilidad anualizada"
              value={signed(metrics.annualisedReturn10Y, metrics)}
              hint="Todo el histórico, hasta 10 años"
            />
            <Fact label="Anualizada a 5 años" value={signed(metrics.annualisedReturn5Y, metrics, 5)} />
            <Fact label="Rentabilidad total" value={signed(metrics.totalReturn, metrics)} />
            <Fact
              label="Volatilidad anual"
              value={metrics.volatility === null ? missing(metrics) : formatRatio(metrics.volatility)}
            />
            <Fact
              label="Caída máxima"
              value={
                metrics.maxDrawdown === null ? missing(metrics) : formatSignedRatio(-Math.abs(metrics.maxDrawdown))
              }
            />
            <Fact
              label="Mejor año"
              value={metrics.bestYearReturn === null ? missing(metrics, 1) : formatSignedRatio(metrics.bestYearReturn)}
              hint={metrics.bestYear ? String(metrics.bestYear) : undefined}
            />
            <Fact
              label="Peor año"
              value={
                metrics.worstYearReturn === null ? missing(metrics, 1) : formatSignedRatio(metrics.worstYearReturn)
              }
              hint={metrics.worstYear ? String(metrics.worstYear) : undefined}
            />
            <Fact label="Peores 12 meses" value={signed(metrics.worst12Months, metrics, 1)} />
            <Fact
              label="Rentabilidad / riesgo"
              value={metrics.returnRiskRatio === null ? missing(metrics) : number.format(metrics.returnRiskRatio)}
              hint="Anualizada entre volatilidad"
            />
            <Fact
              label="Meses positivos"
              value={metrics.positiveMonthsPct === null ? missing(metrics) : formatRatio(metrics.positiveMonthsPct, 0)}
            />
          </FactGrid>
        </>
      )}
    </BlockCard>
  );
}
