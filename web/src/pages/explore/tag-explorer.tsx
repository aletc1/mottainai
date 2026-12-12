import { Fragment, useMemo } from 'react';
import { Link } from 'react-router';
import { ErrorNotice } from '@/components/error-notice';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Skeleton } from '@/components/ui/skeleton';
import { totalIn, useNodeSummary } from '@/hooks/data/classification';
import { useTree } from '@/hooks/data/trees';
import { useDashboardFilters } from '@/hooks/use-dashboard-filters';
import { buildColorMap } from '@/lib/colors';
import { formatMoney } from '@/lib/format';
import { LeafMovements } from '@/pages/explore/leaf-movements';
import { LevelBars, type Bar } from '@/pages/explore/level-bars';
import { TreemapView } from '@/pages/explore/treemap-view';
import { movementsLink } from '@/hooks/use-dashboard-filters';
import { isGuid } from '@/lib/utils';

/**
 * The tag tree, one level at a time. A movement can carry several tags, so the children of a tag can overlap and are never summed: the page says so, with the
 * count when there is one. Totals here are signed (a tag can hold income and spending), so a negative amount is money out.
 */
export function TagExplorer({
  nodeParam,
  view,
  currency,
  goTo
}: {
  nodeParam: string | null;
  view: 'bars' | 'treemap';
  currency: string | null;
  goTo: (key: string | null) => string;
}) {
  const { period, holder, search } = useDashboardFilters();
  const nodeId = nodeParam && isGuid(nodeParam) ? nodeParam : null;
  const summary = useNodeSummary('tag', nodeId, period.from, period.to, holder);
  const { data: tree } = useTree('tags', true);
  const colors = useMemo(
    () => buildColorMap((tree ?? []).map((n) => ({ id: n.id, parentId: n.parentId, color: n.color }))),
    [tree]
  );

  if (summary.error) return <ErrorNotice error={summary.error} />;
  if (summary.isPending) return <Skeleton className="h-72 w-full" />;

  const data = summary.data;
  const code = currency ?? data.totals[0]?.currency ?? data.breakdown.flatMap((b) => b.totals)[0]?.currency ?? 'EUR';
  const total = totalIn(data.totals, code)?.total ?? 0;
  const byId = new Map((tree ?? []).map((n) => [n.id, n]));
  const path: { id: string; name: string }[] = [];
  for (let n = nodeId ? byId.get(nodeId) : undefined; n; n = n.parentId ? byId.get(n.parentId) : undefined) {
    path.unshift({ id: n.id, name: n.name });
  }

  const bars: Bar[] = data.breakdown
    .map((item) => {
      const amount = totalIn(item.totals, code);
      return { item, amount };
    })
    .filter(({ amount }) => amount && amount.total !== 0)
    .map(({ item, amount }) => ({
      key: `${item.role}-${item.nodeId}`,
      name: item.role === 'Self' ? `Directly on ${item.name}` : item.name,
      color: (item.nodeId && colors.get(item.nodeId)) || null,
      value: Math.abs(amount!.total),
      count: amount!.count,
      to: item.role === 'Self' || !item.nodeId ? null : goTo(item.nodeId),
      note: amount!.total < 0 ? 'money out' : 'money in'
    }))
    .sort((a, b) => b.value - a.value);

  const leaf = nodeId !== null && data.breakdown.length === 0;
  const filters = {
    from: period.from,
    to: period.to,
    status: 'Booked',
    ...(nodeId ? { tagId: nodeId } : {}),
    ...(holder === 'joint' ? { joint: 'true' } : holder ? { holderId: holder } : {})
  };
  const seeAll = movementsLink(period, holder, nodeId ? { tagId: nodeId } : {});

  return (
    <div className="space-y-4">
      <Alert>
        <AlertDescription>
          A movement can carry several tags, so tag totals can overlap: do not add them up.
          {data.childrenOverlap &&
            ` ${data.overlapCount} ${data.overlapCount === 1 ? 'movement carries' : 'movements carry'} more than one of these tags, so the parts add up to more than the total.`}
        </AlertDescription>
      </Alert>

      <nav aria-label="Breadcrumb" className="flex flex-wrap items-center gap-1 text-sm">
        <Link to={goTo(null)} className="hover:underline">
          All tags
        </Link>
        {path.map((step, i) => (
          <Fragment key={step.id}>
            <span aria-hidden="true" className="text-muted-foreground">
              ›
            </span>
            {i === path.length - 1 ? (
              <span aria-current="page" className="font-medium">
                {step.name}
              </span>
            ) : (
              <Link to={goTo(step.id)} className="hover:underline">
                {step.name}
              </Link>
            )}
          </Fragment>
        ))}
      </nav>

      <div>
        <p className="text-sm text-muted-foreground">Net total (money in minus money out)</p>
        <p className="text-2xl font-semibold tracking-tight tabular-nums">{formatMoney(total, code)}</p>
      </div>

      {bars.length > 0 &&
        (view === 'treemap' ? (
          <TreemapView
            bars={bars}
            currency={code}
            total={bars.reduce((s, b) => s + b.value, 0)}
            title={path.at(-1)?.name || 'All tags'}
          />
        ) : (
          <LevelBars bars={bars} currency={code} total={0} />
        ))}
      {bars.length === 0 && !leaf && (
        <p className="text-sm text-muted-foreground">No tagged movements in this period.</p>
      )}
      {leaf && <LeafMovements filters={filters} seeAll={seeAll} />}

      <div className="flex flex-wrap gap-3 text-sm">
        {nodeId && (
          <Link to={`/tags/${nodeId}${search}`} className="underline underline-offset-4">
            See how {path.at(-1)?.name} evolves over time
          </Link>
        )}
        {!leaf && nodeId && (
          <Link to={seeAll} className="underline underline-offset-4">
            See the movements
          </Link>
        )}
      </div>
    </div>
  );
}
