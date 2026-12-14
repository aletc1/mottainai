import type { KeyData } from '@/hooks/data/market';
import { useT } from '@/lib/i18n/use-t';
import { formatShortDate, sourceName, taxonomyName } from '@/lib/market';
import { BlockCard, Fact, FactGrid } from '@/pages/market/blocks/block-card';

/** The website of a company is a link only when it is an http(s) address. */
function safeWebsite(value: string | null): string | null {
  try {
    const url = new URL(value ?? '');
    return url.protocol === 'https:' || url.protocol === 'http:' ? url.href : null;
  } catch {
    return null;
  }
}

export function KeyDataBlock({ data }: { data: KeyData | null }) {
  const t = useT();
  const m = t.market;
  const website = safeWebsite(data?.website ?? null);
  // The taxonomy names the sector in the interface language; the source's own words are the fallback for a company not classified yet.
  const sector = taxonomyName(data?.sectorKey, null, t) ?? data?.sector ?? null;
  const industryName = data?.industryKey ? taxonomyName(null, data.industryKey, t) : null;
  const industry = industryName ?? data?.industry ?? null;
  const origin = data?.sectorKey ? (data.classificationOrigin as keyof typeof m.classification | null) : null;
  return (
    <BlockCard
      title={m.keyData.title}
      info={m.keyData.info}
      sourceText={
        data
          ? [
              data.sources.map((source) => sourceName(source, t)).join(' · '),
              data.fetchedAt ? `${m.page.updated} ${formatShortDate(data.fetchedAt)}` : ''
            ]
              .filter(Boolean)
              .join(' · ')
          : undefined
      }
      empty={data ? undefined : m.page.noData}
    >
      {data && (
        <FactGrid>
          <Fact
            label={m.keyData.sector}
            value={sector ?? m.page.noData}
            hint={
              origin && origin in m.classification
                ? m.classification.origin(String(m.classification[origin]))
                : undefined
            }
          />
          {industry && <Fact label={m.keyData.industry} value={industry} />}
          <Fact label={m.keyData.country} value={data.country ?? m.page.noData} />
          <Fact label={m.keyData.exchange} value={data.exchange ?? m.page.noData} />
          <Fact label={m.keyData.currency} value={data.currency ?? m.page.noData} />
          <Fact label={m.keyData.ticker} value={data.ticker ?? m.page.noData} />
          <Fact label={m.keyData.isin} value={data.isin ?? m.page.noData} />
          {website && (
            <Fact
              label={m.keyData.web}
              value={
                <a href={website} target="_blank" rel="noopener noreferrer" className="underline underline-offset-4">
                  {new URL(website).hostname}
                </a>
              }
            />
          )}
        </FactGrid>
      )}
    </BlockCard>
  );
}
