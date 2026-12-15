import { Link, useNavigate } from 'react-router';
import { Badge } from '@/components/ui/badge';
import type { FocusItem, FocusList, FocusStanding } from '@/hooks/data/market-focus';
import { formatDay } from '@/lib/format';
import { usesRegionStanding, type FocusScope } from '@/lib/focus-scope';
import { useT } from '@/lib/i18n/use-t';
import { formatPrice, formatSignedRatio, taxonomyName } from '@/lib/market';
import { InstrumentLogo } from '@/pages/market/instrument-card';
import { ChecksCounts } from '@/pages/market/checks/checks-counts';
import { ValuationBar } from '@/pages/market/focus/valuation-bar';

const SCORE = new Intl.NumberFormat('es-ES', { minimumFractionDigits: 1, maximumFractionDigits: 1 });

/** The standing the list shows: the region's in a plain regional list, the global one everywhere else (a sector's or an industry's has none of its own). */
function standingOf(item: FocusItem, scope: FocusScope): { standing: FocusStanding | null; region: boolean } {
  const region = usesRegionStanding(scope);
  return { standing: region ? item.inRegion : item.global, region };
}

/** The date of the price: the one stored with the run, else the newest price date the run read for the company's region. */
function priceDate(item: FocusItem, data: FocusList['data']): string | null {
  return item.priceAt ?? (item.region ? (data.pricesAsOf[item.region]?.newest ?? null) : null);
}

function Move({ item }: { item: FocusItem }) {
  const t = useT().market.focus.list;
  const m = item.movement;
  if (m?.change === 'Entered')
    return (
      <span title={t.newWords}>
        {t.new}
        <span className="sr-only"> {t.newWords}</span>
      </span>
    );
  if (m?.change === 'Moved' && m.previousRank !== null && m.newRank !== null && m.previousRank !== m.newRank) {
    const places = Math.abs(m.previousRank - m.newRank);
    const up = m.newRank < m.previousRank;
    return (
      <span>
        <span aria-hidden="true">{up ? t.up(places) : t.down(places)}</span>
        <span className="sr-only">{up ? t.upWords(places) : t.downWords(places)}</span>
      </span>
    );
  }
  return (
    <span>
      <span aria-hidden="true">{t.same}</span>
      <span className="sr-only">{t.sameWords}</span>
    </span>
  );
}

function Since({ item, scope }: { item: FocusItem; scope: FocusScope }) {
  const t = useT().market.focus;
  const { standing, region } = standingOf(item, scope);
  if (!standing?.inFocus || !standing.since)
    return <span className="text-sm text-muted-foreground">{t.list.noSince}</span>;
  return (
    <span className="block text-sm">
      {t.list.sinceLine(formatDay(standing.since), standing.consecutiveRuns)}
      <span className="block text-xs text-muted-foreground">
        {region && item.region ? t.list.sinceRegion(t.regions[item.region] ?? item.region) : t.list.sinceGlobal}
      </span>
    </span>
  );
}

function Price({ item, data }: { item: FocusItem; data: FocusList['data'] }) {
  const t = useT().market.focus.list;
  if (!item.range || item.range.price === null) return <span className="text-sm text-muted-foreground">—</span>;
  const price = formatPrice(item.range.price, item.range.currency);
  const date = priceDate(item, data);
  return (
    <span className="text-sm tabular-nums">{date ? t.priceOn(price, formatDay(date)) : t.priceUnknownDate(price)}</span>
  );
}

function RangeCell({ item }: { item: FocusItem }) {
  const t = useT().market.focus.list;
  return item.range ? (
    <ValuationBar range={item.range} />
  ) : (
    <span className="text-sm text-muted-foreground">{t.noRange}</span>
  );
}

function AnalysisMark({ item }: { item: FocusItem }) {
  const t = useT().market.analysis;
  if (!item.analysis) return null;
  return (
    <Badge variant="outline">
      {item.analysis.outOfDate ? t.markOutOfDate : t.markDate(formatDay(item.analysis.savedAt))}
    </Badge>
  );
}

function CompanyName({ item }: { item: FocusItem }) {
  const t = useT();
  const l = t.market.focus.list;
  const where = [item.region ? (t.market.focus.regions[item.region] ?? item.region) : null, item.country]
    .filter(Boolean)
    .join(' · ');
  const sector = taxonomyName(item.sectorKey, item.industryKey, t);
  return (
    <div className="flex min-w-0 items-center gap-3">
      <InstrumentLogo name={item.name} url={item.logoUrl} />
      <div className="min-w-0">
        <Link
          to={`/market/${encodeURIComponent(item.key)}`}
          aria-label={l.open(item.name)}
          className="block truncate text-sm font-medium hover:underline focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none"
        >
          {item.name}
        </Link>
        <p className="truncate text-xs text-muted-foreground tabular-nums">
          {[item.ticker, item.isin].filter(Boolean).join(' · ')}
        </p>
        <p className="truncate text-xs text-muted-foreground md:hidden">
          {[where, sector].filter(Boolean).join(' · ')}
        </p>
      </div>
    </div>
  );
}

function RankCell({ item, scopeIsGlobal }: { item: FocusItem; scopeIsGlobal: boolean }) {
  const t = useT().market.focus.list;
  return (
    <span className="block tabular-nums">
      <span className="text-base font-semibold">{item.rank}</span>
      {!scopeIsGlobal && <span className="block text-xs text-muted-foreground">{t.globalRank(item.globalRank)}</span>}
    </span>
  );
}

const Th = ({ children }: { children: string }) => (
  <th scope="col" className="px-2 py-2 text-left text-xs font-medium text-muted-foreground">
    {children}
  </th>
);

/**
 * The list of a scope: a table on a wide screen (with its caption and column headers) and cards on a phone. Both come from the same items; the one that does not fit the screen is not displayed.
 * Nothing here is coloured except the checks' own icons.
 */
export function FocusRows({
  list,
  scope,
  scopeIsGlobal,
  caption
}: {
  list: FocusList;
  scope: FocusScope;
  scopeIsGlobal: boolean;
  caption: string;
}) {
  const t = useT();
  const l = t.market.focus.list;
  const navigate = useNavigate();
  const open = (key: string) => void navigate(`/market/${encodeURIComponent(key)}`);

  return (
    <>
      <table className="hidden w-full md:table" data-testid="focus-table">
        <caption className="sr-only">{caption}</caption>
        <thead className="border-b">
          <tr>
            <Th>{l.rank}</Th>
            <Th>{l.move}</Th>
            <Th>{l.company}</Th>
            <Th>{l.where}</Th>
            <Th>{l.checks}</Th>
            <Th>{l.score}</Th>
            <Th>{l.range}</Th>
            <Th>{l.implied}</Th>
            <Th>{l.since}</Th>
            <Th>{l.price}</Th>
          </tr>
        </thead>
        <tbody>
          {list.items.map((item) => (
            <tr
              key={item.key}
              data-key={item.key}
              onClick={(event) => {
                // A click on the name is the link's own: only the rest of the row opens the page.
                if (!(event.target as HTMLElement).closest('a')) open(item.key);
              }}
              className="cursor-pointer border-b align-middle transition-colors hover:bg-muted/50"
            >
              <td className="px-2 py-3">
                <RankCell item={item} scopeIsGlobal={scopeIsGlobal} />
              </td>
              <td className="px-2 py-3 text-sm text-muted-foreground tabular-nums">
                <Move item={item} />
              </td>
              <td className="max-w-64 px-2 py-3">
                <CompanyName item={item} />
                <div className="mt-1">
                  <AnalysisMark item={item} />
                </div>
              </td>
              <td className="px-2 py-3 text-xs text-muted-foreground">
                {[item.region ? (t.market.focus.regions[item.region] ?? item.region) : null, item.country]
                  .filter(Boolean)
                  .join(' · ')}
                <span className="block">{taxonomyName(item.sectorKey, item.industryKey, t)}</span>
              </td>
              <td className="px-2 py-3">
                <ChecksCounts summary={item.checks} />
              </td>
              <td className="px-2 py-3 text-sm font-medium tabular-nums">
                {SCORE.format(item.score)}
                <span className="block text-xs font-normal text-muted-foreground">
                  {l.scoreFigures(SCORE.format(item.qualityPct), SCORE.format(item.pricePct))}
                </span>
              </td>
              <td className="px-2 py-3">
                <RangeCell item={item} />
              </td>
              <td className="px-2 py-3 text-sm tabular-nums">
                {item.impliedReturn === null ? l.noReturn : formatSignedRatio(item.impliedReturn)}
              </td>
              <td className="px-2 py-3">
                <Since item={item} scope={scope} />
              </td>
              <td className="px-2 py-3">
                <Price item={item} data={list.data} />
              </td>
            </tr>
          ))}
        </tbody>
      </table>

      <ul className="space-y-3 md:hidden" aria-label={caption} data-testid="focus-cards">
        {list.items.map((item) => (
          <li key={item.key} data-key={item.key} className="space-y-3 rounded-xl border p-3">
            <div className="flex items-start gap-3">
              <div className="w-12 shrink-0 text-center">
                <RankCell item={item} scopeIsGlobal={scopeIsGlobal} />
                <span className="text-xs text-muted-foreground tabular-nums">
                  <Move item={item} />
                </span>
              </div>
              <div className="min-w-0 flex-1 space-y-1">
                <CompanyName item={item} />
                <div className="flex flex-wrap items-center gap-2">
                  <ChecksCounts summary={item.checks} />
                  <AnalysisMark item={item} />
                </div>
              </div>
            </div>
            <div className="grid grid-cols-2 gap-3 text-sm">
              <div>
                <p className="text-xs text-muted-foreground">{l.score}</p>
                <p className="font-medium tabular-nums">{SCORE.format(item.score)}</p>
              </div>
              <div>
                <p className="text-xs text-muted-foreground">{l.implied}</p>
                <p className="tabular-nums">
                  {item.impliedReturn === null ? l.noReturn : formatSignedRatio(item.impliedReturn)}
                </p>
              </div>
              <div className="col-span-2">
                <p className="mb-1 text-xs text-muted-foreground">{l.range}</p>
                <RangeCell item={item} />
              </div>
              <div>
                <p className="text-xs text-muted-foreground">{l.since}</p>
                <Since item={item} scope={scope} />
              </div>
              <div>
                <p className="text-xs text-muted-foreground">{l.price}</p>
                <Price item={item} data={list.data} />
              </div>
            </div>
          </li>
        ))}
      </ul>
    </>
  );
}
