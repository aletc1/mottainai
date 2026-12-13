import { Fragment } from 'react';
import { Link } from 'react-router';
import { ErrorNotice } from '@/components/error-notice';
import { NatureSplit } from '@/components/dashboard/nature-split';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { useCategoryBreakdown } from '@/hooks/data/dashboard';
import { useTree } from '@/hooks/data/trees';
import { movementsLink, useDashboardFilters } from '@/hooks/use-dashboard-filters';
import { buildColorMap, safeColor, NEUTRAL_COLOR } from '@/lib/colors';
import {
  buildIndex,
  isLeaf,
  levelItems,
  natureOfSubtree,
  pathTo,
  resolveKey,
  UNCATEGORISED,
  valueOf,
  type Direction
} from '@/lib/explore';
import { formatMoney } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';
import { LeafMovements } from '@/pages/explore/leaf-movements';
import { LevelBars, type Bar } from '@/pages/explore/level-bars';
import { TreemapView } from '@/pages/explore/treemap-view';
import { useMemo } from 'react';

/** The category tree of the period, one level at a time: bars, then the movements at the leaves. One request answers the whole drill-down. */
export function CategoryExplorer({
  direction,
  view,
  nodeParam,
  currency,
  goTo
}: {
  direction: Direction;
  view: 'bars' | 'treemap';
  nodeParam: string | null;
  currency: string | null;
  goTo: (key: string | null) => string;
}) {
  const t = useT().explore;
  const { period, holder, api, search } = useDashboardFilters();
  const breakdown = useCategoryBreakdown(api);
  const { data: tree } = useTree('categories', true);
  const colors = useMemo(
    () => buildColorMap((tree ?? []).map((n) => ({ id: n.id, parentId: n.parentId, color: n.color }))),
    [tree]
  );

  const block = breakdown.data?.currencies.find((c) => c.currency === currency) ?? breakdown.data?.currencies[0];
  const index = useMemo(() => buildIndex(block?.nodes ?? []), [block]);

  if (breakdown.error) return <ErrorNotice error={breakdown.error} />;
  if (breakdown.isPending) return <Skeleton className="h-72 w-full" />;
  if (!block)
    return (
      <Alert>
        <AlertDescription>{t.noMovementsInPeriod}</AlertDescription>
      </Alert>
    );

  const key = resolveKey(index, nodeParam);
  const node = key ? index.byKey.get(key) : null;
  const path = pathTo(index, key);
  const total = node
    ? (valueOf(node, direction) ?? 0)
    : direction === 'spend'
      ? block.totals.spending
      : block.totals.income;
  const colorOf = (id: string, own: string | null) =>
    id === UNCATEGORISED ? NEUTRAL_COLOR : (colors.get(id) ?? safeColor(own));

  const bars: Bar[] = levelItems(index, key, direction).map((item) => ({
    key: `${item.key}${item.own ? '-own' : ''}`,
    name: item.own ? t.directlyOn(item.name) : item.name,
    color: colorOf(item.key, item.color),
    value: item.value,
    count: item.count,
    to: item.own ? null : goTo(item.key),
    note: item.value < 0 ? t.refundNote : undefined
  }));

  const leaf = key !== null && isLeaf(index, key);
  const nature = natureOfSubtree(index, key);
  const nodeId = node && node.kind !== 'Uncategorised' ? node.id : null;
  const sign = direction === 'income' ? 'credit' : 'debit';
  // The list inside the page and the link to the full list are the same filter, so the two counts agree.
  const narrowing: Record<string, string> =
    key === UNCATEGORISED ? { uncategorised: 'true', sign } : key ? { categoryId: key } : {};
  if (direction === 'income') narrowing.sign = 'credit';
  const seeAll = movementsLink(period, holder, narrowing);
  const leafFilters = {
    from: period.from,
    to: period.to,
    status: 'Booked',
    ...narrowing,
    ...(holder === 'joint' ? { joint: 'true' } : holder ? { holderId: holder } : {})
  };

  return (
    <div className="grid gap-6 lg:grid-cols-[minmax(0,2fr)_minmax(0,1fr)]">
      <div className="space-y-4">
        <nav aria-label={t.breadcrumb} className="flex flex-wrap items-center gap-1 text-sm">
          <Link to={goTo(null)} className="hover:underline">
            {t.allCategories}
          </Link>
          {path.map((step, i) => (
            <Fragment key={step.id ?? UNCATEGORISED}>
              <span aria-hidden="true" className="text-muted-foreground">
                ›
              </span>
              {i === path.length - 1 ? (
                <span aria-current="page" className="font-medium">
                  {step.name || t.uncategorised}
                </span>
              ) : (
                <Link to={goTo(step.kind === 'Uncategorised' ? UNCATEGORISED : step.id)} className="hover:underline">
                  {step.name}
                </Link>
              )}
            </Fragment>
          ))}
        </nav>

        <div>
          <p className="text-sm text-muted-foreground">
            {direction === 'spend' ? t.spending : t.income} · {t.movementCount(node ? node.count : block.totals.count)}
          </p>
          <p className="text-2xl font-semibold tracking-tight tabular-nums">{formatMoney(total, block.currency)}</p>
        </div>

        {bars.length > 0 &&
          (view === 'treemap' ? (
            <TreemapView
              bars={bars}
              currency={block.currency}
              title={path.at(-1)?.name || t.allCategories}
              nameHeader={t.treemapFigure.category}
            />
          ) : (
            <LevelBars bars={bars} currency={block.currency} total={total} />
          ))}
        {bars.length === 0 && !leaf && <p className="text-sm text-muted-foreground">{t.nothingInView}</p>}
        {leaf && <LeafMovements filters={leafFilters} seeAll={seeAll} />}

        <div className="flex flex-wrap gap-3 text-sm">
          {nodeId && (
            <Link to={`/categories/${nodeId}${search}`} className="underline underline-offset-4">
              {t.seeEvolution(node?.name ?? '')}
            </Link>
          )}
          {!leaf && (
            <Link to={seeAll} className="underline underline-offset-4">
              {t.seeMovements}
            </Link>
          )}
          {!leaf && !key && <span className="text-muted-foreground">{t.internalNote}</span>}
        </div>
      </div>

      <div className="space-y-4">
        {direction === 'spend' && (
          <Card>
            <CardHeader>
              <CardTitle>{t.natureTitle}</CardTitle>
            </CardHeader>
            <CardContent>
              <NatureSplit nature={nature} currency={block.currency} />
            </CardContent>
          </Card>
        )}
        <div className="space-y-1 text-sm text-muted-foreground">
          {!key && block.totals.toSavings > 0 && direction === 'spend' && (
            <p>{t.savingsNote(formatMoney(block.totals.toSavings, block.currency))}</p>
          )}
          {!key && block.pending.count > 0 && (
            <p>{t.pendingNote(block.pending.count, formatMoney(block.pending.net, block.currency))}</p>
          )}
          {holder && holder !== 'joint' && <p>{t.holderNote}</p>}
        </div>
      </div>
    </div>
  );
}
