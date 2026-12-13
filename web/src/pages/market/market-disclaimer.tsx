import { useT } from '@/lib/i18n/use-t';

/** Under every market page: the figures inform, they do not advise. */
export function MarketDisclaimer() {
  const t = useT();
  return <p className="border-t pt-4 text-xs text-muted-foreground">{t.market.disclaimer}</p>;
}
