import type { KeyData } from '@/hooks/data/market';
import { sourceName } from '@/lib/market';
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
  const website = safeWebsite(data?.website ?? null);
  return (
    <BlockCard
      title="Datos clave"
      info="Qué es el activo y dónde cotiza: sector, país, mercado y su identificador (ISIN y ticker)."
      sourceText={
        data
          ? [
              data.sources.map(sourceName).join(' · '),
              data.fetchedAt
                ? `act. ${new Date(data.fetchedAt).toLocaleDateString('es-ES', { day: 'numeric', month: 'short' }).replace('.', '')}`
                : ''
            ]
              .filter(Boolean)
              .join(' · ')
          : undefined
      }
      empty={data ? undefined : 'Sin datos.'}
    >
      {data && (
        <FactGrid>
          <Fact label="Sector" value={data.sector ?? 'Sin datos'} />
          {data.industry && <Fact label="Industria" value={data.industry} />}
          <Fact label="País" value={data.country ?? 'Sin datos'} />
          <Fact label="Mercado" value={data.exchange ?? 'Sin datos'} />
          <Fact label="Divisa" value={data.currency ?? 'Sin datos'} />
          <Fact label="Ticker" value={data.ticker ?? 'Sin datos'} />
          <Fact label="ISIN" value={data.isin ?? 'Sin datos'} />
          {website && (
            <Fact
              label="Web"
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
