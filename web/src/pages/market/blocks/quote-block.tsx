import { Badge } from '@/components/ui/badge';
import type { Quote } from '@/hooks/data/market';
import { useT } from '@/lib/i18n/use-t';
import { formatCompactVolume, formatPercentPoints, formatPrice } from '@/lib/market';
import { BlockCard, Fact, FactGrid } from '@/pages/market/blocks/block-card';

export function QuoteBlock({ quote }: { quote: Quote | null }) {
  const m = useT().market;
  const range = (low: number | null, high: number | null, currency: string) =>
    low === null || high === null ? m.page.noData : `${formatPrice(low, currency)} – ${formatPrice(high, currency)}`;

  return (
    <BlockCard
      title={m.quote.title}
      info={m.quote.info}
      source={quote?.source}
      fetchedAt={quote?.fetchedAt}
      empty={quote ? undefined : m.quote.empty}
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
              {quote.marketOpen ? m.quote.open : m.quote.closed}
            </Badge>
          </div>
          <FactGrid>
            <Fact label={m.quote.dayRange} value={range(quote.dayLow, quote.dayHigh, quote.currency)} />
            <Fact label={m.quote.range52} value={range(quote.low52Week, quote.high52Week, quote.currency)} />
            <Fact
              label={m.quote.previousClose}
              value={quote.previousClose === null ? m.page.noData : formatPrice(quote.previousClose, quote.currency)}
            />
            <Fact
              label={m.quote.volume}
              value={quote.volume === null ? m.page.noData : formatCompactVolume(quote.volume)}
            />
            {quote.exchange && <Fact label={m.quote.exchange} value={quote.exchange} />}
            {quote.currency !== quote.originalCurrency && (
              <Fact label={m.quote.originalCurrency} value={quote.originalCurrency} hint={m.quote.convertedHint} />
            )}
          </FactGrid>
        </>
      )}
    </BlockCard>
  );
}
