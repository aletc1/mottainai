import type { Dividends } from '@/hooks/data/market';
import { formatDate } from '@/lib/format';
import { formatPrice, formatRatio } from '@/lib/market';
import { BlockCard, Fact, FactGrid } from '@/pages/market/blocks/block-card';

export function DividendsBlock({ dividends }: { dividends: Dividends | null }) {
  const currency = dividends?.currency ?? 'EUR';
  const accumulating = dividends?.distribution === 'accumulating';
  const noData = !dividends || (dividends.annualRate === null && dividends.events.length === 0);

  return (
    <BlockCard
      title="Dividendos"
      info="Lo que el activo reparte a quien lo tiene. El dividendo anual lo da la fuente; la rentabilidad por dividendo es ese importe entre el precio actual. Un fondo de acumulación no reparte: reinvierte."
      source={dividends?.source}
      fetchedAt={dividends?.fetchedAt}
      empty={
        accumulating
          ? 'Fondo de acumulación: no reparte dividendos, los reinvierte dentro del fondo.'
          : noData
            ? 'Sin datos: no consta ningún dividendo para este activo.'
            : undefined
      }
    >
      {dividends && !noData && !accumulating && (
        <>
          <FactGrid>
            <Fact
              label="Dividendo anual"
              value={dividends.annualRate === null ? 'Sin datos' : formatPrice(dividends.annualRate, currency)}
              hint="Según la fuente"
            />
            <Fact
              label="Rentabilidad por dividendo"
              value={dividends.yield === null ? 'Sin datos' : formatRatio(dividends.yield, 2)}
            />
            <Fact
              label="Pagado en 12 meses"
              value={
                dividends.trailingTwelveMonths === null
                  ? 'Sin datos'
                  : formatPrice(dividends.trailingTwelveMonths, currency)
              }
              hint="Suma de los pagos"
            />
            <Fact
              label="Payout"
              value={dividends.payoutRatio === null ? 'Sin datos' : formatRatio(dividends.payoutRatio, 0)}
            />
            <Fact
              label="Próxima fecha ex-dividendo"
              value={dividends.nextExDate ? formatDate(dividends.nextExDate) : 'Sin datos'}
            />
          </FactGrid>
          {dividends.events.length > 0 && (
            <div className="overflow-x-auto">
              <table className="w-full text-sm">
                <caption className="sr-only">Últimos dividendos</caption>
                <thead>
                  <tr className="border-b text-left text-muted-foreground">
                    <th scope="col" className="py-1.5 pr-3 font-medium">
                      Fecha ex-dividendo
                    </th>
                    <th scope="col" className="py-1.5 text-right font-medium">
                      Importe
                    </th>
                  </tr>
                </thead>
                <tbody>
                  {dividends.events.map((event) => (
                    <tr key={event.exDate} className="border-b last:border-0">
                      <th scope="row" className="py-1.5 pr-3 text-left font-normal">
                        {formatDate(event.exDate)}
                      </th>
                      <td className="py-1.5 text-right tabular-nums">
                        {formatPrice(event.amount, event.currency ?? currency)}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </>
      )}
    </BlockCard>
  );
}
