import type { Dividends } from '@/hooks/data/market';
import { formatDate } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';
import { formatPrice, formatRatio } from '@/lib/market';
import { BlockCard, Fact, FactGrid } from '@/pages/market/blocks/block-card';

export function DividendsBlock({ dividends }: { dividends: Dividends | null }) {
  const m = useT().market;
  const currency = dividends?.currency ?? 'EUR';
  const accumulating = dividends?.distribution === 'accumulating';
  const noData = !dividends || (dividends.annualRate === null && dividends.events.length === 0);

  return (
    <BlockCard
      title={m.dividends.title}
      info={m.dividends.info}
      source={dividends?.source}
      fetchedAt={dividends?.fetchedAt}
      empty={accumulating ? m.dividends.accumulating : noData ? m.dividends.empty : undefined}
    >
      {dividends && !noData && !accumulating && (
        <>
          <FactGrid>
            <Fact
              label={m.dividends.annual}
              value={dividends.annualRate === null ? m.page.noData : formatPrice(dividends.annualRate, currency)}
              hint={m.dividends.annualHint}
            />
            <Fact
              label={m.dividends.yield}
              value={dividends.yield === null ? m.page.noData : formatRatio(dividends.yield, 2)}
            />
            <Fact
              label={m.dividends.ttm}
              value={
                dividends.trailingTwelveMonths === null
                  ? m.page.noData
                  : formatPrice(dividends.trailingTwelveMonths, currency)
              }
              hint={m.dividends.ttmHint}
            />
            <Fact
              label={m.dividends.payout}
              value={dividends.payoutRatio === null ? m.page.noData : formatRatio(dividends.payoutRatio, 0)}
            />
            <Fact
              label={m.dividends.nextEx}
              value={dividends.nextExDate ? formatDate(dividends.nextExDate) : m.page.noData}
            />
          </FactGrid>
          {dividends.events.length > 0 && (
            <div
              role="region"
              aria-label={m.dividends.latest}
              tabIndex={0}
              className="overflow-x-auto focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none"
            >
              <table className="w-full text-sm">
                <caption className="sr-only">{m.dividends.latest}</caption>
                <thead>
                  <tr className="border-b text-left text-muted-foreground">
                    <th scope="col" className="py-1.5 pr-3 font-medium">
                      {m.dividends.colExDate}
                    </th>
                    <th scope="col" className="py-1.5 text-right font-medium">
                      {m.dividends.colAmount}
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
