import { useState } from 'react';
import { ErrorNotice } from '@/components/error-notice';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Skeleton } from '@/components/ui/skeleton';
import { useChangeSet, useChangeSetItems, useChangeSetMutations, type CategoryDiff } from '@/hooks/data/changeSets';
import { useTree } from '@/hooks/data/trees';
import { formatDate, formatDateTime, formatMoney } from '@/lib/format';

const kindLabel: Record<string, string> = {
  RuleApply: 'Rule applied to history',
  RulesApplyAll: 'All rules run',
  Reclassify: 'Bulk change',
  Manual: 'Manual change',
  PostSync: 'After a sync',
  Merge: 'Merge'
};

const skippedLabel: Record<string, string> = {
  'changed-since-draft': 'changed after the draft was made',
  'changed-since-apply': 'changed after the change was applied'
};

/**
 * One change set: its diff (what moves between categories, per currency), the movements, what was skipped, and the button for the next step (apply a draft, undo an applied one).
 * Everything that changes many movements goes through here, so a person always sees the effect before it happens.
 */
export function ChangeSetPanel({ id, onChanged }: { id: string; onChanged?: () => void }) {
  const { data: set, isPending, error } = useChangeSet(id);
  const { data: categories } = useTree('categories', true);
  const [page, setPage] = useState(1);
  const { data: items } = useChangeSetItems(id, page);
  const { apply, undo } = useChangeSetMutations();
  const failure = apply.error ?? undo.error;

  if (isPending) return <Skeleton className="h-40 w-full" />;
  if (error || !set) return <ErrorNotice error={error} />;

  const name = (categoryId: string | null) =>
    categoryId ? (categories?.find((c) => c.id === categoryId)?.path ?? 'Removed category') : 'Uncategorised';
  const pages = items ? Math.max(1, Math.ceil(items.total / items.pageSize)) : 1;
  const byCurrency = new Map<string, CategoryDiff[]>();
  for (const diff of set.summary?.categories ?? [])
    byCurrency.set(diff.currency, [...(byCurrency.get(diff.currency) ?? []), diff]);

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center gap-2">
        <Badge variant={set.status === 'Applied' ? 'default' : 'outline'}>{set.status}</Badge>
        <span className="text-sm">{kindLabel[set.kind] ?? set.kind}</span>
        <span className="text-sm text-muted-foreground">
          {set.itemCount} movement{set.itemCount === 1 ? '' : 's'} · {formatDateTime(set.createdAt)}
        </span>
      </div>

      {set.status === 'Draft' && (
        <p className="text-sm text-muted-foreground">
          This is a draft: nothing has changed yet. It expires {set.expiresAt ? formatDateTime(set.expiresAt) : 'soon'}.
        </p>
      )}
      {set.status === 'Expired' && (
        <p className="text-sm text-muted-foreground">This draft expired. Propose the change again to apply it.</p>
      )}
      {set.kind === 'Merge' && (
        <p className="text-sm text-muted-foreground">
          A merge cannot be undone as a whole: move the movements back by hand if it was a mistake.
        </p>
      )}

      {[...byCurrency.entries()].map(([currency, diffs]) => (
        <div key={currency} className="overflow-x-auto">
          <table className="w-full text-sm">
            <thead>
              <tr className="border-b text-left text-muted-foreground">
                <th className="py-1.5 pr-3 font-medium">Category ({currency})</th>
                <th className="py-1.5 pr-3 text-right font-medium">Before</th>
                <th className="py-1.5 text-right font-medium">After</th>
              </tr>
            </thead>
            <tbody>
              {diffs.map((d) => (
                <tr key={`${d.categoryId}-${currency}`} className="border-b">
                  <td className="py-1.5 pr-3">{name(d.categoryId)}</td>
                  <td className="py-1.5 pr-3 text-right whitespace-nowrap tabular-nums">
                    {d.beforeCount} · {formatMoney(d.beforeTotal, currency)}
                  </td>
                  <td className="py-1.5 text-right whitespace-nowrap tabular-nums">
                    {d.afterCount} · {formatMoney(d.afterTotal, currency)}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      ))}
      {set.summary && (set.summary.tags.length > 0 || set.summary.movementTypeChanges > 0) && (
        <p className="text-sm text-muted-foreground">
          {set.summary.tags.reduce((n, t) => n + t.added, 0)} tags added,{' '}
          {set.summary.tags.reduce((n, t) => n + t.removed, 0)} removed, {set.summary.movementTypeChanges} movement
          types changed.
        </p>
      )}

      {set.skippedCount > 0 && (
        <div className="rounded-lg border border-destructive/40 p-3 text-sm">
          <p className="font-medium">
            {set.skippedCount} movement{set.skippedCount === 1 ? ' was' : 's were'} skipped
          </p>
          <p className="text-muted-foreground">
            Someone or something changed them in the meantime, so they were left as they are:{' '}
            {[...new Set(set.skipped.map((s) => skippedLabel[s.code] ?? s.code))].join(', ')}.
          </p>
        </div>
      )}

      {items && items.items.length > 0 && (
        <div className="space-y-2">
          <div className="overflow-x-auto">
            <table className="w-full text-sm">
              <thead>
                <tr className="border-b text-left text-muted-foreground">
                  <th className="py-1.5 pr-3 font-medium">Date</th>
                  <th className="py-1.5 pr-3 text-right font-medium">Amount</th>
                  <th className="py-1.5 pr-3 font-medium">Movement</th>
                  <th className="py-1.5 pr-3 font-medium">Before → after</th>
                  <th className="py-1.5 font-medium">Result</th>
                </tr>
              </thead>
              <tbody>
                {items.items.map((i) => (
                  <tr key={i.transactionId} className="border-b">
                    <td className="py-1.5 pr-3 whitespace-nowrap">{formatDate(i.bookingDate)}</td>
                    <td className="py-1.5 pr-3 text-right whitespace-nowrap tabular-nums">
                      {formatMoney(i.amount, i.currency)}
                    </td>
                    <td className="max-w-56 truncate py-1.5 pr-3">{i.counterpartyName ?? i.description}</td>
                    <td className="py-1.5 pr-3">
                      {i.beforeCategory ?? 'Uncategorised'} → {i.afterCategory ?? 'Uncategorised'}
                      {i.beforeMovementType !== i.afterMovementType && (
                        <span className="text-muted-foreground">
                          {' '}
                          ({i.beforeMovementType} → {i.afterMovementType})
                        </span>
                      )}
                    </td>
                    <td className="py-1.5 whitespace-nowrap text-muted-foreground">{i.outcome}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {pages > 1 && (
            <div className="flex items-center justify-between gap-2">
              <Button variant="outline" size="sm" disabled={page <= 1} onClick={() => setPage(page - 1)}>
                Previous
              </Button>
              <span className="text-sm text-muted-foreground">
                Page {page} of {pages}
              </span>
              <Button variant="outline" size="sm" disabled={page >= pages} onClick={() => setPage(page + 1)}>
                Next
              </Button>
            </div>
          )}
        </div>
      )}

      <ErrorNotice error={failure} />
      <div className="flex gap-2">
        {set.status === 'Draft' && (
          <Button
            disabled={apply.isPending}
            onClick={() =>
              apply.mutate(set.id, {
                onSuccess: () => onChanged?.()
              })
            }
          >
            Apply {set.itemCount} change{set.itemCount === 1 ? '' : 's'}
          </Button>
        )}
        {set.status === 'Applied' && set.kind !== 'Merge' && (
          <Button
            variant="outline"
            disabled={undo.isPending}
            onClick={() =>
              undo.mutate(set.id, {
                onSuccess: () => onChanged?.()
              })
            }
          >
            Undo
          </Button>
        )}
      </div>
    </div>
  );
}
