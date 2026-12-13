import { Badge } from '@/components/ui/badge';
import type { Quote } from '@/hooks/data/market';
import { formatCompactVolume, formatPercentPoints, formatPrice } from '@/lib/market';
import { BlockCard, Fact, FactGrid } from '@/pages/market/blocks/block-card';

function range(low: number | null, high: number | null, currency: string) {
  return low === null || high === null ? 'Sin datos' : `${formatPrice(low, currency)} – ${formatPrice(high, currency)}`;
}

export function QuoteBlock({ quote }: { quote: Quote | null }) {
  return (
    <BlockCard
      title="Cotización"
      info="El último precio conocido y cómo se ha movido hoy. Con el mercado cerrado es el precio de cierre de la última sesión."
      source={quote?.source}
      fetchedAt={quote?.fetchedAt}
      empty={quote ? undefined : 'Sin precio disponible: ninguna fuente ha dado una cotización para este activo.'}
    >
      {quote && (
        <>
          <div className="flex flex-wrap items-baseline gap-3">
            <p className="text-3xl font-semibold tabular-nums">{formatPrice(quote.price, quote.currency)}</p>
            {quote.changePercent !== null && (
              <p className="text-sm font-medium tabular-nums">
                {quote.change !== null &&
                  `${quote.change > 0 ? '+' : quote.change < 0 ? '−' : ''}${formatPrice(Math.abs(quote.change), quote.currency)} · `}
                {formatPercentPoints(quote.changePercent)}
              </p>
            )}
            <Badge variant={quote.marketOpen ? 'default' : 'secondary'}>
              {quote.marketOpen ? 'Mercado abierto' : 'Mercado cerrado'}
            </Badge>
          </div>
          <FactGrid>
            <Fact label="Rango del día" value={range(quote.dayLow, quote.dayHigh, quote.currency)} />
            <Fact label="Rango de 52 semanas" value={range(quote.low52Week, quote.high52Week, quote.currency)} />
            <Fact
              label="Cierre anterior"
              value={quote.previousClose === null ? 'Sin datos' : formatPrice(quote.previousClose, quote.currency)}
            />
            <Fact label="Volumen" value={quote.volume === null ? 'Sin datos' : formatCompactVolume(quote.volume)} />
            {quote.exchange && <Fact label="Mercado" value={quote.exchange} />}
            {quote.currency !== quote.originalCurrency && (
              <Fact
                label="Divisa original"
                value={quote.originalCurrency}
                hint="Convertido con el último tipo del BCE"
              />
            )}
          </FactGrid>
        </>
      )}
    </BlockCard>
  );
}
