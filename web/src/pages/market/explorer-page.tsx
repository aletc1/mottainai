import { Search } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router';
import { Segmented } from '@/components/dashboard/segmented';
import { ErrorNotice } from '@/components/error-notice';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Skeleton } from '@/components/ui/skeleton';
import {
  useInstrumentList,
  useInstrumentSections,
  useLookupInstrument,
  type InstrumentSummary
} from '@/hooks/data/market';
import { useT } from '@/lib/i18n/use-t';
import { CLASS_CHIPS, isAssetClass, isIsinLike, type AssetClass } from '@/lib/market';
import { cn } from '@/lib/utils';
import { InstrumentCard } from '@/pages/market/instrument-card';
import { explorerFilterParams, readExplorerFilters } from '@/lib/explorer-filters';
import { ExplorerFilters } from '@/pages/market/explorer-filters';
import { MarketDisclaimer } from '@/pages/market/market-disclaimer';
import { MarketTabs } from '@/pages/market/market-tabs';

const SECTION_SIZE = 8;
type View = 'curated' | 'type';

const number = new Intl.NumberFormat('es-ES', { useGrouping: 'always' });

function CardGrid({ items }: { items: InstrumentSummary[] }) {
  return (
    <ul className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
      {items.map((item) => (
        <li key={item.key}>
          <InstrumentCard instrument={item} />
        </li>
      ))}
    </ul>
  );
}

/** An ISIN the catalogue does not list may still be a stock or an ETF: a person can ask for it to be looked up and added, and lands on its page. */
function IsinLookup({ isin }: { isin: string }) {
  const m = useT().market.explorer.lookup;
  const navigate = useNavigate();
  const lookup = useLookupInstrument();
  const value = isin.trim().toUpperCase();
  return (
    <div className="space-y-2 rounded-lg border p-4 text-sm">
      <p className="font-medium">{m.lead(value)}</p>
      <p className="text-muted-foreground">{m.hint}</p>
      <Button
        variant="outline"
        disabled={lookup.isPending}
        onClick={() => lookup.mutate(value, { onSuccess: (instrument) => navigate(`/market/${instrument.key}`) })}
      >
        {lookup.isPending ? m.working : m.action}
      </Button>
      <ErrorNotice error={lookup.error} />
    </div>
  );
}

function Chip({
  active,
  label,
  count,
  onClick
}: {
  active: boolean;
  label: string;
  count: number | undefined;
  onClick: () => void;
}) {
  return (
    <button
      type="button"
      aria-pressed={active}
      onClick={onClick}
      className={cn(
        'min-h-8 rounded-full border px-3 text-sm font-medium transition-colors',
        active ? 'border-foreground bg-foreground text-background' : 'text-muted-foreground hover:text-foreground'
      )}
    >
      {label}
      {count !== undefined && <span className="ml-1.5 tabular-nums opacity-80">{number.format(count)}</span>}
    </button>
  );
}

/** The explorer: everything that can be bought, searchable, by type. The order is curated, not a popularity ranking. */
export function ExplorerPage() {
  const t = useT();
  const m = t.market;
  const [params, setParams] = useSearchParams();
  const q = params.get('q') ?? '';
  const typeParam = params.get('type');
  const type: AssetClass | 'all' = isAssetClass(typeParam) ? typeParam : 'all';
  const view: View = params.get('view') === 'type' ? 'type' : 'curated';
  const [text, setText] = useState(q);

  // Reads the address as it is now, not as it was when the render closed over it: a search that fires after a chip was clicked must not undo the chip.
  const update = (changes: Record<string, string | null>) => {
    const next = new URLSearchParams(window.location.search);
    for (const [key, value] of Object.entries(changes)) {
      if (value) next.set(key, value);
      else next.delete(key);
    }
    setParams(next, { replace: true });
  };

  // The search follows the typing after a pause, so each key does not become a request.
  useEffect(() => {
    if (text === q) return;
    const handle = setTimeout(() => update({ q: text.trim() || null }), 300);
    return () => clearTimeout(handle);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [text]);

  // The filters narrow the explorer to stocks and apply before the counts; they are in the address like the search and the type.
  const filters = readExplorerFilters(params);
  const narrow = {
    noAlerts: filters.noAlerts,
    noDebtAlerts: filters.noDebtAlerts,
    inFocus: filters.inFocus,
    screen: filters.screen,
    region: filters.region,
    sector: filters.sector,
    industry: filters.industry
  };
  const sections = view === 'type' && type === 'all';
  const list = useInstrumentList({ q, type, derivatives: false, ...narrow }, !sections);
  const counts = list.data?.pages[0]?.counts;
  const firstCounts = useInstrumentList({ q, type: 'all', derivatives: false, ...narrow }, sections);
  const chipCounts = counts ?? firstCounts.data?.pages[0]?.counts;
  const visibleChips = CLASS_CHIPS.filter((chip) => chip !== 'other' || (chipCounts?.other ?? 0) > 0);
  const sectionTypes = visibleChips.filter((value) => (chipCounts?.[value] ?? 0) > 0);
  const sectionData = useInstrumentSections(
    sectionTypes,
    { q, derivatives: false, ...narrow },
    SECTION_SIZE,
    sections && chipCounts !== undefined
  );

  const items = list.data?.pages.flatMap((page) => page.items) ?? [];
  const sentinel = useRef<HTMLDivElement>(null);
  const { hasNextPage, isFetchingNextPage, fetchNextPage } = list;
  useEffect(() => {
    const node = sentinel.current;
    if (!node || !hasNextPage || sections || typeof IntersectionObserver === 'undefined') return;
    const observer = new IntersectionObserver((entries) => {
      if (entries.some((entry) => entry.isIntersecting) && !isFetchingNextPage) void fetchNextPage();
    });
    observer.observe(node);
    return () => observer.disconnect();
  }, [hasNextPage, isFetchingNextPage, fetchNextPage, sections, items.length]);

  const total = chipCounts?.all;

  return (
    <div className="space-y-5">
      <MarketTabs />
      <header className="space-y-1">
        <h1 className="text-2xl font-semibold tracking-tight">{m.explorer.title}</h1>
        <p className="text-sm text-muted-foreground">
          {total === undefined ? m.explorer.leadEmpty : m.explorer.lead(number.format(total))} {m.explorer.curatedNote}
        </p>
      </header>

      <div className="flex flex-wrap items-center gap-3">
        <div className="relative min-w-60 flex-1">
          <Search
            className="pointer-events-none absolute top-2.5 left-3 size-4 text-muted-foreground"
            aria-hidden="true"
          />
          <Input
            type="search"
            role="searchbox"
            aria-label={m.explorer.searchLabel}
            placeholder={m.explorer.searchLabel}
            className="pl-9"
            value={text}
            maxLength={80}
            onChange={(event) => setText(event.target.value)}
          />
        </div>
        <Segmented
          label={m.explorer.view}
          value={view}
          options={[
            { value: 'curated', label: m.explorer.viewCurated },
            { value: 'type', label: m.explorer.viewByType }
          ]}
          onChange={(value) => update({ view: value === 'type' ? 'type' : null })}
        />
      </div>

      <ExplorerFilters filters={filters} onChange={(next) => update(explorerFilterParams(next))} />

      <div className="flex flex-wrap gap-2" role="group" aria-label={m.explorer.typeGroup}>
        <Chip
          active={type === 'all'}
          label={m.explorer.all}
          count={chipCounts?.all}
          onClick={() => update({ type: null })}
        />
        {visibleChips.map((chip) => (
          <Chip
            key={chip}
            active={type === chip}
            label={m.classes[chip]}
            count={chipCounts?.[chip]}
            onClick={() => update({ type: chip })}
          />
        ))}
      </div>

      <ErrorNotice error={list.error} />

      {sections ? (
        <div className="space-y-6">
          {sectionTypes.map((value, index) => {
            const data = sectionData[index]?.data;
            const label = m.classes[value];
            return (
              <section key={value} className="space-y-3" aria-label={label}>
                <div className="flex items-baseline justify-between gap-2">
                  <h2 className="text-lg font-medium">
                    {label}{' '}
                    <span className="text-sm font-normal text-muted-foreground tabular-nums">
                      {number.format(chipCounts?.[value] ?? 0)}
                    </span>
                  </h2>
                  {(chipCounts?.[value] ?? 0) > SECTION_SIZE && (
                    <Button variant="link" size="sm" onClick={() => update({ type: value })}>
                      {m.explorer.seeAll(number.format(chipCounts?.[value] ?? 0))}
                    </Button>
                  )}
                </div>
                {data ? <CardGrid items={data.items} /> : <Skeleton className="h-24 w-full" />}
              </section>
            );
          })}
          {chipCounts && sectionTypes.length === 0 && (
            <p className="text-sm text-muted-foreground">{m.explorer.noResultsShort}</p>
          )}
          {chipCounts && sectionTypes.length === 0 && isIsinLike(q) && <IsinLookup isin={q} />}
        </div>
      ) : (
        <>
          {list.isPending && <Skeleton className="h-40 w-full" />}
          {list.data && items.length === 0 && (
            <p className="text-sm text-muted-foreground">{m.explorer.noResults(q)}</p>
          )}
          {list.data && items.length === 0 && isIsinLike(q) && <IsinLookup isin={q} />}
          <CardGrid items={items} />
          <div ref={sentinel} />
          {hasNextPage && (
            <div className="text-center">
              <Button variant="outline" disabled={isFetchingNextPage} onClick={() => void fetchNextPage()}>
                {isFetchingNextPage ? m.explorer.loading : m.explorer.seeMore}
              </Button>
            </div>
          )}
        </>
      )}

      <MarketDisclaimer />
    </div>
  );
}
