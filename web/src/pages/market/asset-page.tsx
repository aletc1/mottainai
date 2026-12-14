import { ArrowLeft, ExternalLink } from 'lucide-react';
import { useState } from 'react';
import { Link, useParams } from 'react-router';
import { Segmented } from '@/components/dashboard/segmented';
import { ErrorNotice } from '@/components/error-notice';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Skeleton } from '@/components/ui/skeleton';
import { useInstrument, type Basis, type InstrumentDetail, type PageBlock, type Range } from '@/hooks/data/market';
import { useDisplayCurrency } from '@/hooks/use-display-currency';
import { useT } from '@/lib/i18n/use-t';
import { classLabel, describeNotice, isMarketKey } from '@/lib/market';
import { NotFoundPage } from '@/pages/not-found/not-found-page';
import { AboutBlock } from '@/pages/market/blocks/about-block';
import { AnalysisBlock } from '@/pages/market/blocks/analysis-block';
import { CatalogueBlock } from '@/pages/market/blocks/catalogue-block';
import { DividendsBlock } from '@/pages/market/blocks/dividends-block';
import { AnnualAccountsBlock } from '@/pages/market/blocks/annual-accounts-block';
import { KeyDataBlock } from '@/pages/market/blocks/key-data-block';
import { PriceChart } from '@/pages/market/blocks/price-chart';
import { QuoteBlock } from '@/pages/market/blocks/quote-block';
import { RiskBlock } from '@/pages/market/blocks/risk-block';
import { SimulatorBlock } from '@/pages/market/blocks/simulator-block';
import { InstrumentLogo } from '@/pages/market/instrument-card';
import { MarketDisclaimer } from '@/pages/market/market-disclaimer';

function Header({ detail, logo }: { detail: InstrumentDetail; logo: string | null }) {
  const t = useT();
  const { header } = detail;
  const identity = [header.ticker, header.isin].filter(Boolean).join(' · ');
  return (
    <header className="flex flex-wrap items-start gap-4">
      <InstrumentLogo name={header.name} url={logo} size="lg" />
      <div className="min-w-0 flex-1 space-y-1.5">
        <h1 className="text-2xl font-semibold tracking-tight">{header.name}</h1>
        {header.subtitle && <p className="text-sm text-muted-foreground">{header.subtitle}</p>}
        <div className="flex flex-wrap items-center gap-1.5">
          <Badge variant="secondary">{classLabel(header.assetClass, header.etpKind, t)}</Badge>
          {header.derivatives.map((derivative) => (
            <Badge key={derivative} variant="outline">
              {derivative}
            </Badge>
          ))}
          {identity && <span className="text-xs text-muted-foreground tabular-nums">{identity}</span>}
        </div>
      </div>
      {detail.brokerUrl && (
        <Button asChild variant="outline">
          <a href={detail.brokerUrl} target="_blank" rel="noopener noreferrer">
            {t.market.page.openBroker}
            <ExternalLink aria-hidden="true" />
          </a>
        </Button>
      )}
    </header>
  );
}

function Blocks({ detail, instrumentKey }: { detail: InstrumentDetail; instrumentKey: string }) {
  const t = useT();
  const [currency, setCurrency] = useDisplayCurrency();
  const [basis, setBasis] = useState<Basis>('PriceOnly');
  const [range, setRange] = useState<Range>('1Y');
  const has = (block: PageBlock) => detail.blocks.includes(block);
  const priced = has('chart');
  const metrics = detail.risk[basis];

  return (
    <div className="space-y-5">
      <Header detail={detail} logo={detail.header.logoUrl} />

      {detail.notices.length > 0 && (
        <Alert>
          <AlertDescription>
            <ul className="space-y-1">
              {detail.notices.map((notice) => (
                <li key={notice}>{describeNotice(notice, t)}</li>
              ))}
            </ul>
          </AlertDescription>
        </Alert>
      )}

      {priced && (
        <div className="flex flex-wrap items-center gap-3">
          <Segmented
            label={t.market.page.currency}
            value={currency}
            options={[
              { value: 'EUR', label: '€' },
              { value: 'USD', label: '$' }
            ]}
            onChange={setCurrency}
          />
          <Segmented
            label={t.market.page.basis}
            value={basis}
            options={[
              { value: 'TotalReturn', label: t.market.page.basisTotal },
              { value: 'PriceOnly', label: t.market.page.basisPrice }
            ]}
            onChange={setBasis}
          />
        </div>
      )}

      {detail.blocks.map((block) => {
        switch (block) {
          case 'chart':
            return (
              <PriceChart
                key={block}
                instrumentKey={instrumentKey}
                range={range}
                onRange={setRange}
                basis={basis}
                currency={currency}
                marketOpen={detail.quote?.marketOpen ?? false}
              />
            );
          case 'quote':
            return <QuoteBlock key={block} quote={detail.quote} />;
          case 'risk':
            return (
              <RiskBlock
                key={block}
                metrics={metrics}
                basis={basis}
                source="yahoo"
                fetchedAt={metrics?.computedAt ?? null}
              />
            );
          case 'simulator':
            return (
              <SimulatorBlock
                key={block}
                instrumentKey={instrumentKey}
                basis={basis}
                currency={currency}
                cannotBeBought={detail.cannotBeBought}
              />
            );
          case 'dividends':
            return <DividendsBlock key={block} dividends={detail.dividends} />;
          case 'keyData':
            return <KeyDataBlock key={block} data={detail.keyData} />;
          case 'annualAccounts':
            return (
              <AnnualAccountsBlock
                key={block}
                accounts={detail.annualAccounts}
                personalUseOff={detail.notices.includes('fundamentals:personal-use-disabled')}
              />
            );
          case 'about':
            return <AboutBlock key={block} about={detail.about} />;
          case 'analysis':
            return (
              <AnalysisBlock
                key={block}
                instrumentKey={instrumentKey}
                name={detail.header.name}
                reference={detail.header.isin ?? detail.header.ticker ?? instrumentKey}
              />
            );
          case 'catalogue':
            return <CatalogueBlock key={block} catalogue={detail.catalogue} />;
        }
      })}
    </div>
  );
}

/** The page of one instrument: only the blocks its class has (the API says which), each with its source and the time it was updated. */
export function AssetPage() {
  const t = useT();
  const { key } = useParams();
  const valid = isMarketKey(key);
  const [currency] = useDisplayCurrency();
  const query = useInstrument(key, currency, valid);

  if (!valid || (query.error && 'status' in query.error && query.error.status === 404)) return <NotFoundPage />;

  return (
    <div className="space-y-5">
      <Button asChild variant="ghost" size="sm">
        <Link to="/market">
          <ArrowLeft aria-hidden="true" />
          {t.market.page.back}
        </Link>
      </Button>
      {query.isPending && (
        <div className="space-y-4">
          <Skeleton className="h-16 w-full" />
          <Skeleton className="h-80 w-full" />
        </div>
      )}
      <ErrorNotice error={query.error} />
      {query.data && <Blocks detail={query.data} instrumentKey={key} />}
      <MarketDisclaimer />
    </div>
  );
}
