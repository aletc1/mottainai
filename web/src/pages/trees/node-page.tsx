import { useMemo } from 'react';
import { Link, useParams, useSearchParams } from 'react-router';
import { DataTable } from '@/components/dashboard/data-table';
import { NodeSearch } from '@/components/dashboard/node-search';
import { Segmented } from '@/components/dashboard/segmented';
import { ErrorNotice } from '@/components/error-notice';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Skeleton } from '@/components/ui/skeleton';
import { useNodeEvolution, useNodeSummary, type AmountTotal } from '@/hooks/data/classification';
import { useTree, type TreeKind } from '@/hooks/data/trees';
import { transactionFilters, useDashboardFilters } from '@/hooks/use-dashboard-filters';
import { buildColorMap } from '@/lib/colors';
import { currenciesOf, directionSign, prepareEvolution, yoyText } from '@/lib/evolution';
import { formatMoney } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';
import { addDays } from '@/lib/period';
import { isGuid } from '@/lib/utils';
import { NotFoundPage } from '@/pages/not-found/not-found-page';
import { EvolutionChart } from '@/pages/trees/evolution-chart';

function Money({ totals }: { totals: AmountTotal[] }) {
  if (totals.length === 0) return <span className="text-muted-foreground">—</span>;
  // One line per currency: amounts of different currencies are never added.
  return (
    <>
      {totals.map((t) => (
        <span key={t.currency} className="block whitespace-nowrap tabular-nums">
          {formatMoney(t.total, t.currency)} <span className="text-xs text-muted-foreground">({t.count})</span>
        </span>
      ))}
    </>
  );
}

/** One category or tag: how it evolves by month or year split by its children, and its total for the period in force. */
export function NodePage({ kind }: { kind: TreeKind }) {
  const { id } = useParams();
  return isGuid(id) ? <Node kind={kind} id={id} /> : <NotFoundPage />;
}

/** The first day of the month `months` back from today: where the monthly series starts. */
function monthsAgo(today: string, months: number): string {
  const [year, month] = today.split('-').map(Number);
  const index = year * 12 + (month - 1) - months;
  return `${Math.floor(index / 12)}-${String((index % 12) + 1).padStart(2, '0')}-01`;
}

const MONTHS_SHOWN = 36;

function Node({ kind, id }: { kind: TreeKind; id: string }) {
  const t = useT().trees;
  const n = t.node;
  const tree = kind === 'categories' ? 'category' : 'tag';
  const route = kind === 'categories' ? '/categories' : '/tags';
  const [params, setParams] = useSearchParams();
  const { period, holder, search, today } = useDashboardFilters();
  const { data: nodes } = useTree(kind, true);
  const node = nodes?.find((n) => n.id === id);
  const colors = useMemo(
    () => buildColorMap((nodes ?? []).map((n) => ({ id: n.id, parentId: n.parentId, color: n.color }))),
    [nodes]
  );

  // By month unless the address asks for years: the months are what a person reading a category over time wants first.
  const yearly = params.get('g') === 'year';
  const summary = useNodeSummary(tree, id, period.from, period.to, holder);
  const evolution = useNodeEvolution(
    tree,
    id,
    yearly ? 'year' : 'month',
    holder,
    yearly ? null : { from: monthsAgo(today, MONTHS_SHOWN - 1), to: today }
  );

  const buckets = evolution.data?.buckets;
  const currencies = currenciesOf(buckets ?? []);
  const currency = currencies.includes(params.get('c') ?? '') ? (params.get('c') as string) : (currencies[0] ?? null);
  const net = (buckets ?? []).reduce((sum, b) => sum + (b.totals.find((t) => t.currency === currency)?.total ?? 0), 0);
  const sign = directionSign(kind === 'categories' ? (node?.kind ?? null) : null, net);
  const evo = prepareEvolution(buckets ?? [], currency, sign, yearly ? 'year' : 'month');

  const setParam = (key: string, value: string) => {
    const next = new URLSearchParams(params);
    next.set(key, value);
    setParams(next, { replace: true });
  };
  const childLink = (nodeId: string | null) => (nodeId && nodeId !== id ? `${route}/${nodeId}${search}` : null);
  const rowLink = (start: string, end: string) => {
    const filters = transactionFilters({ from: start, to: end }, holder);
    filters.set(kind === 'categories' ? 'categoryId' : 'tagId', id);
    return `/transactions?${filters.toString()}`;
  };

  const lastWhole = [...evo.rows].reverse().find((r) => !r.partial);
  const summaryText =
    evo.rows.length === 0
      ? n.noMovements
      : n.summary(
          node?.name ?? n.thisNode,
          sign === 1,
          formatMoney(lastWhole?.total ?? evo.rows.at(-1)!.total, evo.currency!),
          lastWhole?.period ?? evo.rows.at(-1)!.period,
          lastWhole?.yoy != null ? yoyText(lastWhole.yoy) : null,
          yearly
        );

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="space-y-1">
          <p className="text-sm text-muted-foreground">
            <Link to={route} className="hover:underline">
              {t[kind].title}
            </Link>
          </p>
          <h1 className="text-2xl font-semibold tracking-tight">{node?.path ?? '…'}</h1>
        </div>
        <NodeSearch />
      </div>

      <section className="space-y-3" aria-label={n.evolution}>
        <div className="flex flex-wrap items-center gap-3">
          <Segmented
            label={n.granularity}
            value={yearly ? 'year' : 'month'}
            options={[
              { value: 'month', label: n.byMonth },
              { value: 'year', label: n.byYear }
            ]}
            onChange={(value) => setParam('g', value)}
          />
          {currencies.length > 1 && (
            <label className="flex items-center gap-1.5 text-sm text-muted-foreground">
              {n.currency}
              <select
                className="h-9 rounded-lg border bg-background px-2 text-sm text-foreground"
                value={currency ?? ''}
                onChange={(event) => setParam('c', event.target.value)}
              >
                {currencies.map((code) => (
                  <option key={code} value={code}>
                    {code}
                  </option>
                ))}
              </select>
            </label>
          )}
          {!yearly && <span className="text-xs text-muted-foreground">{n.lastMonths(MONTHS_SHOWN)}</span>}
        </div>

        <ErrorNotice error={evolution.error} />
        {evolution.isPending && <Skeleton className="h-72 w-full" />}
        {evolution.data && evo.rows.length === 0 && (
          <Alert>
            <AlertDescription>{n.noBooked(Boolean(holder))}</AlertDescription>
          </Alert>
        )}
        {evo.rows.length > 0 && (
          <>
            {evolution.data?.childrenOverlap && <p className="text-sm text-muted-foreground">{n.overlapNote}</p>}
            <EvolutionChart
              evolution={evo}
              colors={colors}
              title={n.chartTitle(node?.name ?? n.nodeFallback, yearly)}
              summary={summaryText}
              yearly={yearly}
            />
            <DataTable
              caption={n.tableCaption(node?.path ?? n.nodeFallback, yearly, evo.currency!)}
              columns={[
                { key: 'period', header: yearly ? n.colYear : n.colMonth },
                { key: 'total', header: n.colTotal, numeric: true },
                { key: 'yoy', header: yearly ? n.colVsYear : n.colVsMonth, numeric: true },
                ...evo.series.map((s) => ({
                  key: s.key,
                  header: s.role === 'Self' ? n.onThisNode : s.name || n.uncategorised,
                  numeric: true
                })),
                { key: 'movements', header: n.colMovements }
              ]}
              rows={evo.rows.map((row) => ({
                period: (
                  <>
                    {row.period}
                    {row.partial && (
                      <abbr title={n.partialTitle} className="ml-0.5 no-underline">
                        *
                      </abbr>
                    )}
                  </>
                ),
                total: formatMoney(row.total, evo.currency!),
                yoy: yoyText(row.yoy),
                ...Object.fromEntries(
                  evo.series.map((s) => [s.key, formatMoney(row.parts[s.key] ?? 0, evo.currency!)])
                ),
                movements: (
                  <Link to={rowLink(row.start, addDays(row.end, 0))} className="underline underline-offset-4">
                    {n.see}
                  </Link>
                )
              }))}
            />
            <p className="text-xs text-muted-foreground">{n.footnote(sign === 1)}</p>
          </>
        )}
      </section>

      <ErrorNotice error={summary.error} />
      {summary.isPending && <Skeleton className="h-32 w-full" />}
      {summary.data && (
        <section className="space-y-3" aria-label={n.totalForPeriod}>
          <h2 className="text-lg font-medium first-letter:uppercase">{n.totalFor(period.label)}</h2>
          <p className="text-2xl font-semibold">
            <Money totals={summary.data.totals} />
          </p>
          {summary.data.pending.length > 0 && (
            <p className="text-sm text-muted-foreground">
              {n.pendingNotCounted} <Money totals={summary.data.pending} />
            </p>
          )}
          {summary.data.childrenOverlap && (
            <p className="text-sm text-muted-foreground">{n.overlapCount(summary.data.overlapCount)}</p>
          )}
          {summary.data.breakdown.length > 0 && (
            <table className="w-full max-w-xl text-sm">
              <caption className="sr-only">{n.breakdownCaption}</caption>
              <tbody>
                {summary.data.breakdown.map((b) => (
                  <tr key={`${b.role}-${b.nodeId}`} className="border-b">
                    <th scope="row" className="py-1.5 pr-3 text-left font-normal">
                      {childLink(b.nodeId) ? (
                        <Link to={childLink(b.nodeId)!} className="hover:underline">
                          {b.name}
                        </Link>
                      ) : (
                        <span className="text-muted-foreground">
                          {b.role === 'Self' ? n.directlyOnThis : b.name || n.uncategorised}
                        </span>
                      )}
                    </th>
                    <td className="py-1.5 text-right">
                      <Money totals={b.totals} />
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
          <p className="text-sm">
            <Link
              to={`/explore?${new URLSearchParams([...new URLSearchParams(search), ['tree', tree], ['node', id]]).toString()}`}
              className="underline underline-offset-4"
            >
              {n.openInExplorer}
            </Link>
          </p>
        </section>
      )}
    </div>
  );
}
