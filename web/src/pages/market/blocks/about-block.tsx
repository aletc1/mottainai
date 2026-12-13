import type { About } from '@/hooks/data/market';
import { BlockCard } from '@/pages/market/blocks/block-card';

const WIKIPEDIA = /^https:\/\/[a-z]{2,3}\.wikipedia\.org\//;

export function AboutBlock({ about }: { about: About | null }) {
  const fromWikipedia = about !== null && WIKIPEDIA.test(about.sourceUrl);
  return (
    <BlockCard
      title="Sobre el activo"
      info="Una descripción breve de qué es y a qué se dedica."
      sourceText={
        about
          ? fromWikipedia
            ? `Wikipedia · act. ${new Date(about.fetchedAt).toLocaleDateString('es-ES', { day: 'numeric', month: 'short' }).replace('.', '')}`
            : ''
          : undefined
      }
      empty={about ? undefined : 'Sin datos: no tenemos una descripción de este activo.'}
    >
      {about && (
        <>
          <p className="text-sm leading-relaxed">{about.text}</p>
          {fromWikipedia && (
            <p className="text-xs text-muted-foreground">
              Texto de{' '}
              <a
                href={about.sourceUrl}
                target="_blank"
                rel="noopener noreferrer"
                className="underline underline-offset-4"
              >
                {about.title} en Wikipedia
              </a>
              , disponible bajo licencia {about.licence}.
            </p>
          )}
        </>
      )}
    </BlockCard>
  );
}
