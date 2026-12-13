import { Badge } from '@/components/ui/badge';
import type { CatalogueData } from '@/hooks/data/market';
import { useT } from '@/lib/i18n/use-t';
import { BlockCard, Fact, FactGrid } from '@/pages/market/blocks/block-card';

export function CatalogueBlock({ catalogue }: { catalogue: CatalogueData | null }) {
  const m = useT().market;
  return (
    <BlockCard
      title={m.catalogue.title}
      info={m.catalogue.info}
      source={catalogue?.source}
      fetchedAt={catalogue?.fetchedAt}
      empty={catalogue ? undefined : m.page.noData}
    >
      {catalogue && (
        <>
          <FactGrid>
            <Fact label={m.catalogue.rawType} value={catalogue.rawType} />
            <Fact label={m.catalogue.sector} value={catalogue.sectorText ?? m.page.noData} />
            <Fact label={m.catalogue.country} value={catalogue.country ?? m.page.noData} />
            {catalogue.issuer && <Fact label={m.catalogue.issuer} value={catalogue.issuer} />}
          </FactGrid>
          {catalogue.indices.length > 0 && (
            <div className="flex flex-wrap items-center gap-1.5">
              <span className="text-xs text-muted-foreground">{m.catalogue.indices}</span>
              {catalogue.indices.map((index) => (
                <Badge key={index} variant="outline">
                  {index}
                </Badge>
              ))}
            </div>
          )}
        </>
      )}
    </BlockCard>
  );
}
