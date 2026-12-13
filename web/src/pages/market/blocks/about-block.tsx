import type { About } from '@/hooks/data/market';
import { useT } from '@/lib/i18n/use-t';
import { formatShortDate } from '@/lib/market';
import { BlockCard } from '@/pages/market/blocks/block-card';

const WIKIPEDIA = /^https:\/\/[a-z]{2,3}\.wikipedia\.org\//;

export function AboutBlock({ about }: { about: About | null }) {
  const m = useT().market;
  const fromWikipedia = about !== null && WIKIPEDIA.test(about.sourceUrl);
  return (
    <BlockCard
      title={m.about.title}
      info={m.about.info}
      sourceText={
        about ? (fromWikipedia ? `Wikipedia · ${m.page.updated} ${formatShortDate(about.fetchedAt)}` : '') : undefined
      }
      empty={about ? undefined : m.about.empty}
    >
      {about && (
        <>
          <p className="text-sm leading-relaxed">{about.text}</p>
          {fromWikipedia && (
            <p className="text-xs text-muted-foreground">
              {m.about.textFrom}{' '}
              <a
                href={about.sourceUrl}
                target="_blank"
                rel="noopener noreferrer"
                className="underline underline-offset-4"
              >
                {m.about.onWikipedia(about.title)}
              </a>
              {m.about.licence(about.licence)}
            </p>
          )}
        </>
      )}
    </BlockCard>
  );
}
