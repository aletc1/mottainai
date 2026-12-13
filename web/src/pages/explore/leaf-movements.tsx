import { Link } from 'react-router';
import { ErrorNotice } from '@/components/error-notice';
import { Skeleton } from '@/components/ui/skeleton';
import { noFilters, useTransactions, type TransactionFilters } from '@/hooks/data/transactions';
import { formatDate, formatMoney } from '@/lib/format';

const shown = 15;

/** What is behind a leaf: its booked movements for the period and holder, newest first, with a link to the full list. Amounts keep the bank's sign. */
export function LeafMovements({ filters, seeAll }: { filters: Partial<TransactionFilters>; seeAll: string }) {
  const { data, isPending, error } = useTransactions({ ...noFilters, ...filters });

  if (error) return <ErrorNotice error={error} />;
  if (isPending) return <Skeleton className="h-40 w-full" />;
  if (data.items.length === 0) return <p className="text-sm text-muted-foreground">No movements in this period.</p>;

  return (
    <section className="space-y-2" aria-label="Movements">
      <ul className="divide-y rounded-lg border">
        {data.items.slice(0, shown).map((t) => (
          <li key={t.id} className="flex items-baseline justify-between gap-3 px-3 py-2 text-sm">
            <span className="min-w-0">
              <span className="block truncate">{t.counterpartyName ?? t.description ?? '—'}</span>
              <span className="text-xs text-muted-foreground">
                {formatDate(t.bookingDate)} · {t.accountName}
              </span>
            </span>
            <span className="shrink-0 font-medium tabular-nums">{formatMoney(t.amount, t.currency)}</span>
          </li>
        ))}
      </ul>
      <Link to={seeAll} className="text-sm underline underline-offset-4">
        {data.total > shown ? `See all ${data.total} movements` : 'Open in the transactions list'}
      </Link>
    </section>
  );
}
