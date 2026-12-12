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
import { addDays, todayLocal } from '@/lib/period';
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
function monthsAgo(months: number): string {
  const today = todayLocal();
  const [year, month] = today.split('-').map(Number);
  const index = year * 12 + (month - 1) - months;
  return `${Math.floor(index / 12)}-${String((index % 12) + 1).padStart(2, '0')}-01`;
}

const MONTHS_SHOWN = 36;

function Node({ kind, id }: { kind: TreeKind; id: string }) {
  const tree = kind === 'categories' ? 'category' : 'tag';
  const route = kind === 'categories' ? '/categories' : '/tags';
  const [params, setParams] = useSearchParams();
  const { period, holder, search } = useDashboardFilters();
  const { data: nodes } = useTree(kind, true);
  const node = nodes?.find((n) => n.id === id);
  const colors = useMemo(
    () => buildColorMap((nodes ?? []).map((n) => ({ id: n.id, parentId: n.parentId, color: n.color }))),
    [nodes]
  );

  const yearly = params.get('g') !== 'month';
  const summary = useNodeSummary(tree, id, period.from, period.to, holder);
  const evolution = useNodeEvolution(
    tree,
    id,
    yearly ? 'year' : 'month',
    holder,
    yearly ? null : { from: monthsAgo(MONTHS_SHOWN - 1), to: todayLocal() }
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

  const direction = sign === 1 ? 'income' : 'spending';
  const lastWhole = [...evo.rows].reverse().find((r) => !r.partial);
  const summaryText =
    evo.rows.length === 0
      ? 'There are no movements for this node yet.'
      : `${node?.name ?? 'This node'} ${direction}: ${formatMoney(lastWhole?.total ?? evo.rows.at(-1)!.total, evo.currency!)} in ${lastWhole?.period ?? evo.rows.at(-1)!.period}${
          lastWhole?.yoy != null ? `, ${yoyText(lastWhole.yoy)} on the ${yearly ? 'year' : 'same month'} before` : ''
        }.`;

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="space-y-1">
          <p className="text-sm text-muted-foreground">
            <Link to={route} className="hover:underline">
              {kind === 'categories' ? 'Categories' : 'Tags'}
            </Link>
          </p>
          <h1 className="text-2xl font-semibold tracking-tight">{node?.path ?? '…'}</h1>
        </div>
        <NodeSearch />
      </div>

      <section className="space-y-3" aria-label="Evolution">
        <div className="flex flex-wrap items-center gap-3">
          <Segmented
            label="Granularity"
            value={yearly ? 'year' : 'month'}
            options={[
              { value: 'month', label: 'By month' },
              { value: 'year', label: 'By year' }
            ]}
            onChange={(value) => setParam('g', value)}
          />
          {currencies.length > 1 && (
            <label className="flex items-center gap-1.5 text-sm text-muted-foreground">
              Currency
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
          {!yearly && <span className="text-xs text-muted-foreground">Last {MONTHS_SHOWN} months</span>}
        </div>

        <ErrorNotice error={evolution.error} />
        {evolution.isPending && <Skeleton className="h-72 w-full" />}
        {evolution.data && evo.rows.length === 0 && (
          <Alert>
            <AlertDescription>No booked movements for this node{holder ? ' and holder' : ''} yet.</AlertDescription>
          </Alert>
        )}
        {evo.rows.length > 0 && (
          <>
            {evolution.data?.childrenOverlap && (
              <p className="text-sm text-muted-foreground">
                A movement can carry several tags, so the parts can add up to more than the total.
              </p>
            )}
            <EvolutionChart
              evolution={evo}
              colors={colors}
              title={`${node?.name ?? 'Node'} by ${yearly ? 'year' : 'month'}`}
              summary={summaryText}
              yearly={yearly}
            />
            <DataTable
              caption={`${node?.path ?? 'Node'} by ${yearly ? 'year' : 'month'}, in ${evo.currency}`}
              columns={[
                { key: 'period', header: yearly ? 'Year' : 'Month' },
                { key: 'total', header: 'Total', numeric: true },
                { key: 'yoy', header: yearly ? 'vs previous year' : 'vs a year earlier', numeric: true },
                ...evo.series.map((s) => ({
                  key: s.key,
                  header: s.role === 'Self' ? 'On this node' : s.name || 'Uncategorised',
                  numeric: true
                })),
                { key: 'movements', header: 'Movements' }
              ]}
              rows={evo.rows.map((row) => ({
                period: (
                  <>
                    {row.period}
                    {row.partial && (
                      <abbr
                        title="Partial: the history does not cover the whole period yet"
                        className="ml-0.5 no-underline"
                      >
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
                    See
                  </Link>
                )
              }))}
            />
            <p className="text-xs text-muted-foreground">
              * Partial: the history does not cover the whole period (or it is still running), so it is not compared.
              Amounts are {sign === 1 ? 'income' : 'money out'}, shown positive.
            </p>
          </>
        )}
      </section>

      <ErrorNotice error={summary.error} />
      {summary.isPending && <Skeleton className="h-32 w-full" />}
      {summary.data && (
        <section className="space-y-3" aria-label="Total for the period">
          <h2 className="text-lg font-medium first-letter:uppercase">Total for {period.label}</h2>
          <p className="text-2xl font-semibold">
            <Money totals={summary.data.totals} />
          </p>
          {summary.data.pending.length > 0 && (
            <p className="text-sm text-muted-foreground">
              Pending, not counted above: <Money totals={summary.data.pending} />
            </p>
          )}
          {summary.data.childrenOverlap && (
            <p className="text-sm text-muted-foreground">
              {summary.data.overlapCount} movement{summary.data.overlapCount === 1 ? ' carries' : 's carry'} more than
              one of these tags, so the parts add up to more than the total.
            </p>
          )}
          {summary.data.breakdown.length > 0 && (
            <table className="w-full max-w-xl text-sm">
              <caption className="sr-only">Breakdown of the total by child</caption>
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
                          {b.role === 'Self' ? 'Directly on this node' : b.name || 'Uncategorised'}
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
              Open in the explorer
            </Link>
          </p>
        </section>
      )}
    </div>
  );
}
