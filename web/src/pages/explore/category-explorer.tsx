import { Fragment } from 'react';
import { Link, useNavigate } from 'react-router';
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
import { formatMoney, formatPercent } from '@/lib/format';
import type { NatureKey } from '@/lib/nature';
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
  goTo,
  nature,
  natureTo
}: {
  direction: Direction;
  view: 'bars' | 'treemap';
  nodeParam: string | null;
  currency: string | null;
  goTo: (key: string | null) => string;
  /** Only the spending of this part of the fixed / essential / discretionary / variable split; `''` for all of it. */
  nature: NatureKey | '';
  /** The explorer address for a part of the split (null for all spending), keeping the place in the tree. */
  natureTo: (nature: NatureKey | null) => string;
}) {
  const messages = useT();
  const navigate = useNavigate();
  const t = messages.explore;
  const dashboardT = messages.dashboard;
  const { period, holder, api, search } = useDashboardFilters();
  const breakdown = useCategoryBreakdown(api, true, nature);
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
  // The whole of what the page is about, whatever the filter: the figure a share "of everything" is taken from.
  const whole = direction === 'spend' ? block.totals.spending : block.totals.income;
  const total = node
    ? (valueOf(node, direction) ?? 0)
    : nature
      ? levelItems(index, null, direction).reduce((sum, item) => sum + item.value, 0)
      : whole;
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
  // With a part ticked the tree only holds that part, so at the top the card keeps showing the whole period's split: the other parts to tick, and what the ticked one is of the total.
  const natureSplit = nature && !key ? block.nature : natureOfSubtree(index, key);
  const nodeId = node && node.kind !== 'Uncategorised' ? node.id : null;
  const sign = direction === 'income' ? 'credit' : 'debit';
  // The list inside the page and the link to the full list are the same filter, so the two counts agree.
  const narrowing: Record<string, string> =
    key === UNCATEGORISED ? { uncategorised: 'true', sign } : key ? { categoryId: key } : {};
  if (direction === 'income') narrowing.sign = 'credit';
  if (nature) narrowing.nature = nature;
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
        {nature && (
          <p className="flex flex-wrap items-center gap-2 text-sm">
            <span className="inline-flex min-h-8 items-center rounded-full border bg-muted/50 px-3">
              {t.onlyNature(dashboardT.nature[nature])}
            </span>
            <Link to={natureTo(null)} className="underline underline-offset-4">
              {t.clearNature}
            </Link>
          </p>
        )}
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
          {whole > 0 && (nature || node) && (
            <p className="text-sm text-muted-foreground">
              {nature
                ? t.natureShare(formatPercent(total / whole), formatMoney(whole, block.currency))
                : t.shareOfAll(formatPercent(total / whole), formatMoney(whole, block.currency), direction)}
            </p>
          )}
        </div>

        {bars.length > 0 &&
          (view === 'treemap' ? (
            <TreemapView
              bars={bars}
              currency={block.currency}
              title={path.at(-1)?.name || t.allCategories}
              nameHeader={t.treemapFigure.category}
              whole={key ? whole : undefined}
            />
          ) : (
            <LevelBars
              bars={bars}
              currency={block.currency}
              total={total}
              whole={whole}
              parentName={path.at(-1)?.name || undefined}
            />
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
            <CardContent className="space-y-3">
              <p className="text-xs text-muted-foreground">{t.natureHint}</p>
              <NatureSplit
                nature={natureSplit}
                currency={block.currency}
                showTotal={false}
                selected={nature}
                onSelect={(part) => navigate(natureTo(part))}
                movementsTo={(part) => movementsLink(period, holder, { ...narrowing, nature: part, status: 'Booked' })}
              />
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
