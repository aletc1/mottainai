import { Link } from 'react-router';
import { ErrorNotice } from '@/components/error-notice';
import { Skeleton } from '@/components/ui/skeleton';
import { noFilters, useTransactions, type TransactionFilters } from '@/hooks/data/transactions';
import { formatDate, formatMoney } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';

const shown = 15;

/** What is behind a leaf: its booked movements for the period and holder, newest first, with a link to the full list. Amounts keep the bank's sign. */
export function LeafMovements({ filters, seeAll }: { filters: Partial<TransactionFilters>; seeAll: string }) {
  const t = useT().explore;
  const { data, isPending, error } = useTransactions({ ...noFilters, ...filters });

  if (error) return <ErrorNotice error={error} />;
  if (isPending) return <Skeleton className="h-40 w-full" />;
  if (data.items.length === 0) return <p className="text-sm text-muted-foreground">{t.noMovementsInPeriod}</p>;

  return (
    <section className="space-y-2" aria-label={t.leaf.movements}>
      <ul className="divide-y rounded-lg border">
        {data.items.slice(0, shown).map((m) => (
          <li key={m.id} className="flex items-baseline justify-between gap-3 px-3 py-2 text-sm">
            <span className="min-w-0">
              <span className="block truncate">{m.counterpartyName ?? m.description ?? '—'}</span>
              <span className="text-xs text-muted-foreground">
                {formatDate(m.bookingDate)} · {m.accountName}
              </span>
            </span>
            <span className="shrink-0 font-medium tabular-nums">{formatMoney(m.amount, m.currency)}</span>
          </li>
        ))}
      </ul>
      <Link to={seeAll} className="text-sm underline underline-offset-4">
        {data.total > shown ? t.leaf.seeAll(data.total) : t.leaf.openInList}
      </Link>
    </section>
  );
}
