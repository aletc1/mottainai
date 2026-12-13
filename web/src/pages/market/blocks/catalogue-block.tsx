import { Badge } from '@/components/ui/badge';
import type { CatalogueData } from '@/hooks/data/market';
import { BlockCard, Fact, FactGrid } from '@/pages/market/blocks/block-card';

export function CatalogueBlock({ catalogue }: { catalogue: CatalogueData | null }) {
  return (
    <BlockCard
      title="Datos del catálogo"
      info="Cómo figura el activo en el catálogo del que partimos: su tipo tal cual lo da la fuente, el sector, el emisor y los índices a los que pertenece."
      source={catalogue?.source}
      fetchedAt={catalogue?.fetchedAt}
      empty={catalogue ? undefined : 'Sin datos.'}
    >
      {catalogue && (
        <>
          <FactGrid>
            <Fact label="Tipo en el catálogo" value={catalogue.rawType} />
            <Fact label="Sector" value={catalogue.sectorText ?? 'Sin datos'} />
            <Fact label="País" value={catalogue.country ?? 'Sin datos'} />
            {catalogue.issuer && <Fact label="Emisor" value={catalogue.issuer} />}
          </FactGrid>
          {catalogue.indices.length > 0 && (
            <div className="flex flex-wrap items-center gap-1.5">
              <span className="text-xs text-muted-foreground">Índices</span>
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
