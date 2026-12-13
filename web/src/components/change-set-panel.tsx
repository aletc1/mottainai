import { useState } from 'react';
import { ErrorNotice } from '@/components/error-notice';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Skeleton } from '@/components/ui/skeleton';
import { useChangeSet, useChangeSetItems, useChangeSetMutations, type CategoryDiff } from '@/hooks/data/changeSets';
import { useTree } from '@/hooks/data/trees';
import { formatDate, formatDateTime, formatMoney } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';

/**
 * One change set: its diff (what moves between categories, per currency), the movements, what was skipped, and the button for the next step (apply a draft, undo an applied one).
 * Everything that changes many movements goes through here, so a person always sees the effect before it happens.
 */
export function ChangeSetPanel({ id, onChanged }: { id: string; onChanged?: () => void }) {
  const t = useT();
  const cs = t.changeSets;
  const p = cs.panel;
  const { data: set, isPending, error } = useChangeSet(id);
  const { data: categories } = useTree('categories', true);
  const [page, setPage] = useState(1);
  const { data: items } = useChangeSetItems(id, page);
  const { apply, undo } = useChangeSetMutations();
  const failure = apply.error ?? undo.error;

  if (isPending) return <Skeleton className="h-40 w-full" />;
  if (error || !set) return <ErrorNotice error={error} />;

  const name = (categoryId: string | null) =>
    categoryId ? (categories?.find((c) => c.id === categoryId)?.path ?? p.removedCategory) : p.uncategorised;
  const pages = items ? Math.max(1, Math.ceil(items.total / items.pageSize)) : 1;
  const byCurrency = new Map<string, CategoryDiff[]>();
  for (const diff of set.summary?.categories ?? [])
    byCurrency.set(diff.currency, [...(byCurrency.get(diff.currency) ?? []), diff]);

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center gap-2">
        <Badge variant={set.status === 'Applied' ? 'default' : 'outline'}>{cs.status[set.status] ?? set.status}</Badge>
        <span className="text-sm">{cs.kind[set.kind] ?? set.kind}</span>
        <span className="text-sm text-muted-foreground">
          {cs.movements(set.itemCount)} · {formatDateTime(set.createdAt)}
        </span>
      </div>

      {set.status === 'Draft' && (
        <p className="text-sm text-muted-foreground">{p.draft(set.expiresAt ? formatDateTime(set.expiresAt) : null)}</p>
      )}
      {set.status === 'Expired' && <p className="text-sm text-muted-foreground">{p.expired}</p>}
      {set.kind === 'Merge' && <p className="text-sm text-muted-foreground">{p.mergeNote}</p>}

      {[...byCurrency.entries()].map(([currency, diffs]) => (
        <div key={currency} className="overflow-x-auto">
          <table className="w-full text-sm">
            <thead>
              <tr className="border-b text-left text-muted-foreground">
                <th className="py-1.5 pr-3 font-medium">{p.categoryColumn(currency)}</th>
                <th className="py-1.5 pr-3 text-right font-medium">{p.before}</th>
                <th className="py-1.5 text-right font-medium">{p.after}</th>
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
          {p.summary(
            set.summary.tags.reduce((n, x) => n + x.added, 0),
            set.summary.tags.reduce((n, x) => n + x.removed, 0),
            set.summary.movementTypeChanges
          )}
        </p>
      )}

      {set.skippedCount > 0 && (
        <div className="rounded-lg border border-destructive/40 p-3 text-sm">
          <p className="font-medium">{p.skipped(set.skippedCount)}</p>
          <p className="text-muted-foreground">
            {p.skippedNote([...new Set(set.skipped.map((s) => p.skippedReason[s.code] ?? s.code))].join(', '))}
          </p>
        </div>
      )}

      {items && items.items.length > 0 && (
        <div className="space-y-2">
          <div className="overflow-x-auto">
            <table className="w-full text-sm">
              <thead>
                <tr className="border-b text-left text-muted-foreground">
                  <th className="py-1.5 pr-3 font-medium">{p.date}</th>
                  <th className="py-1.5 pr-3 text-right font-medium">{p.amount}</th>
                  <th className="py-1.5 pr-3 font-medium">{p.movement}</th>
                  <th className="py-1.5 pr-3 font-medium">{p.beforeAfter}</th>
                  <th className="py-1.5 font-medium">{p.result}</th>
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
                      {i.beforeCategory ?? p.uncategorised} → {i.afterCategory ?? p.uncategorised}
                      {i.beforeMovementType !== i.afterMovementType && (
                        <span className="text-muted-foreground">
                          {' '}
                          ({cs.movementTypes[i.beforeMovementType] ?? i.beforeMovementType} →{' '}
                          {cs.movementTypes[i.afterMovementType] ?? i.afterMovementType})
                        </span>
                      )}
                    </td>
                    <td className="py-1.5 whitespace-nowrap text-muted-foreground">
                      {cs.outcome[i.outcome] ?? i.outcome}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {pages > 1 && (
            <div className="flex items-center justify-between gap-2">
              <Button variant="outline" size="sm" disabled={page <= 1} onClick={() => setPage(page - 1)}>
                {cs.previous}
              </Button>
              <span className="text-sm text-muted-foreground">{cs.page(page, pages)}</span>
              <Button variant="outline" size="sm" disabled={page >= pages} onClick={() => setPage(page + 1)}>
                {cs.next}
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
            {p.apply(set.itemCount)}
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
            {p.undo}
          </Button>
        )}
      </div>
    </div>
  );
}
