import { useState } from 'react';
import { Link, useParams } from 'react-router';
import { ErrorNotice } from '@/components/error-notice';
import { Skeleton } from '@/components/ui/skeleton';
import { useNodeEvolution, useNodeSummary, type AmountTotal } from '@/hooks/data/classification';
import { useTree, type TreeKind } from '@/hooks/data/trees';
import { formatMoney } from '@/lib/format';
import { isGuid } from '@/lib/utils';
import { NotFoundPage } from '@/pages/not-found/not-found-page';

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

/** One category or tag: its total for a period split by its children, and a table by year with the parts that make up each. */
export function NodePage({ kind }: { kind: TreeKind }) {
  const { id } = useParams();
  return isGuid(id) ? <Node kind={kind} id={id} /> : <NotFoundPage />;
}

function Node({ kind, id }: { kind: TreeKind; id: string }) {
  const tree = kind === 'categories' ? 'category' : 'tag';
  const route = kind === 'categories' ? '/categories' : '/tags';
  const { data: nodes } = useTree(kind, true);
  const node = nodes?.find((n) => n.id === id);
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const summary = useNodeSummary(tree, id, from, to);
  const evolution = useNodeEvolution(tree, id, 'year');

  // The series runs up to today; years without a single movement at either end say nothing.
  const buckets = (() => {
    const all = evolution.data?.buckets ?? [];
    const filled = all.map((b, i) => (b.totals.length > 0 ? i : -1)).filter((i) => i >= 0);
    return filled.length === 0 ? [] : all.slice(filled[0], filled[filled.length - 1] + 1);
  })();

  const link = (nodeId: string | null) => (nodeId && nodeId !== id ? `${route}/${nodeId}` : null);

  return (
    <div className="space-y-6">
      <div className="space-y-1">
        <p className="text-sm text-muted-foreground">
          <Link to={route} className="hover:underline">
            {kind === 'categories' ? 'Categories' : 'Tags'}
          </Link>
        </p>
        <h1 className="text-2xl font-semibold tracking-tight">{node?.path ?? '…'}</h1>
      </div>

      <div className="grid max-w-md gap-3 sm:grid-cols-2">
        <label className="space-y-1.5 text-sm">
          From
          <input
            type="date"
            className="h-8 w-full rounded-lg border bg-background px-2"
            value={from}
            onChange={(e) => setFrom(e.target.value)}
          />
        </label>
        <label className="space-y-1.5 text-sm">
          To
          <input
            type="date"
            className="h-8 w-full rounded-lg border bg-background px-2"
            value={to}
            onChange={(e) => setTo(e.target.value)}
          />
        </label>
      </div>

      <ErrorNotice error={summary.error ?? evolution.error} />
      {summary.isPending && <Skeleton className="h-32 w-full" />}
      {summary.data && (
        <section className="space-y-3">
          <h2 className="text-lg font-medium">Total for the period</h2>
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
              <tbody>
                {summary.data.breakdown.map((b) => (
                  <tr key={`${b.role}-${b.nodeId}`} className="border-b">
                    <td className="py-1.5 pr-3">
                      {link(b.nodeId) ? (
                        <Link to={link(b.nodeId)!} className="hover:underline">
                          {b.name}
                        </Link>
                      ) : (
                        <span className="text-muted-foreground">
                          {b.role === 'Self' ? 'Directly on this node' : b.name || 'Uncategorised'}
                        </span>
                      )}
                    </td>
                    <td className="py-1.5 text-right">
                      <Money totals={b.totals} />
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </section>
      )}

      {evolution.data && buckets.length > 0 && (
        <section className="space-y-3">
          <h2 className="text-lg font-medium">By year</h2>
          <div className="overflow-x-auto">
            <table className="w-full text-sm">
              <thead>
                <tr className="border-b text-left text-muted-foreground">
                  <th className="py-1.5 pr-3 font-medium">Year</th>
                  <th className="py-1.5 pr-3 text-right font-medium">Total</th>
                  {buckets[0].breakdown.map((b) => (
                    <th key={`${b.role}-${b.nodeId}`} className="py-1.5 pr-3 text-right font-medium">
                      {b.role === 'Self' ? 'On this node' : b.name || 'Uncategorised'}
                    </th>
                  ))}
                </tr>
              </thead>
              <tbody>
                {buckets.map((bucket) => (
                  <tr key={bucket.period} className="border-b">
                    <td className="py-1.5 pr-3 whitespace-nowrap">
                      {bucket.period}
                      {bucket.partial && (
                        <span className="ml-1 text-xs text-muted-foreground" title="Not a full year of data">
                          (partial)
                        </span>
                      )}
                    </td>
                    <td className="py-1.5 pr-3 text-right">
                      <Money totals={bucket.totals} />
                    </td>
                    {bucket.breakdown.map((b) => (
                      <td key={`${b.role}-${b.nodeId}`} className="py-1.5 pr-3 text-right">
                        <Money totals={b.totals} />
                      </td>
                    ))}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </section>
      )}
    </div>
  );
}
