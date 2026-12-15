import { Badge } from '@/components/ui/badge';
import { useInstrumentChecks, type InstrumentDetail, type Quote } from '@/hooks/data/market';
import { useT } from '@/lib/i18n/use-t';
import { formatPercentPoints, formatPrice } from '@/lib/market';
import { ChecksCounts } from '@/pages/market/checks/checks-counts';
import { InstrumentLogo } from '@/pages/market/instrument-card';

function Change({ quote }: { quote: Quote }) {
  if (quote.changePercent === null) return null;
  const sign = quote.change === null ? '' : quote.change > 0 ? '+' : quote.change < 0 ? '−' : '';
  return (
    <span className="text-sm font-medium tabular-nums">
      {quote.change !== null && `${sign}${formatPrice(Math.abs(quote.change), quote.currency)} · `}
      {formatPercentPoints(quote.changePercent)}
    </span>
  );
}

/**
 * The page's key figures, kept in view while it scrolls: price and change, the 52-week range and, for a stock, how many checks are alerts, warnings and fine (counts only, never a grade).
 * Neutral colours: the checks' own icons are the only colour, as everywhere else.
 */
export function AssetSummaryBar({ detail, instrumentKey }: { detail: InstrumentDetail; instrumentKey: string }) {
  const t = useT();
  const m = t.market;
  const quote = detail.quote;
  const hasChecks = detail.blocks.includes('checks');
  // The same query as the checks block, so it costs no extra request. Nothing is shown while it loads or if it fails: "no checks" would be wrong.
  const checks = useInstrumentChecks(instrumentKey, hasChecks);
  // Without a quote the bar has only the counts: nothing to show until they are there.
  if (!quote && !(hasChecks && checks.data)) return null;

  const low = quote?.low52Week;
  const high = quote?.high52Week;
  return (
    <section
      aria-label={m.page.summaryLabel}
      className="sticky top-0 z-30 -mx-4 flex flex-wrap items-center gap-x-5 gap-y-1 border-b bg-background/95 px-4 py-2 backdrop-blur"
    >
      <div className="hidden min-w-0 items-center gap-2 sm:flex">
        <InstrumentLogo name={detail.header.name} url={detail.header.logoUrl} size="sm" />
        <span className="max-w-48 truncate text-sm font-medium">{detail.header.name}</span>
      </div>
      {quote && (
        <>
          <div className="flex flex-wrap items-baseline gap-x-2">
            <span className="text-xl font-semibold tabular-nums">{formatPrice(quote.price, quote.currency)}</span>
            <Change quote={quote} />
            <Badge variant={quote.marketOpen ? 'default' : 'secondary'}>
              {quote.marketOpen ? m.quote.open : m.quote.closed}
            </Badge>
          </div>
          <p className="text-xs text-muted-foreground">
            {m.quote.range52}{' '}
            <span className="font-medium text-foreground tabular-nums">
              {low == null || high == null
                ? m.page.noData
                : `${formatPrice(low, quote.currency)} – ${formatPrice(high, quote.currency)}`}
            </span>
          </p>
        </>
      )}
      {hasChecks && checks.data && (
        <a
          href="#block-checks"
          className="ml-auto rounded-md hover:bg-muted focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none"
        >
          <ChecksCounts summary={checks.data.summary} />
        </a>
      )}
    </section>
  );
}
