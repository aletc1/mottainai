import { useState } from 'react';
import { ErrorNotice } from '@/components/error-notice';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Skeleton } from '@/components/ui/skeleton';
import { useAccountSummary } from '@/hooks/data/accounts';
import { useToday } from '@/hooks/use-today';
import { formatDate, formatMoney } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';

/**
 * One month of one account, for comparing with the bank's own app: the number of movements, the first and last date, the credits and the debits.
 * The oldest date at the bottom says how far back the import reached.
 */
export function AccountSummary({ accountId }: { accountId: string }) {
  const t = useT();
  const s = t.accounts.summary;
  const currentMonth = useToday().slice(0, 7);
  const [month, setMonth] = useState(currentMonth);
  const { data, isPending, error } = useAccountSummary(accountId, month);

  return (
    <div className="space-y-3">
      <div className="max-w-48 space-y-1.5">
        <Label htmlFor={`month-${accountId}`}>{s.month}</Label>
        <Input
          id={`month-${accountId}`}
          type="month"
          value={month}
          onChange={(event) => event.target.value && setMonth(event.target.value)}
        />
      </div>
      <ErrorNotice error={error} />
      {isPending && <Skeleton className="h-24 w-full" />}
      {data && (
        <>
          <dl className="grid grid-cols-2 gap-x-4 gap-y-1 text-sm sm:grid-cols-3">
            <div>
              <dt className="text-muted-foreground">{s.bookedMovements}</dt>
              <dd className="font-medium">
                {data.bookedCount}
                {data.pendingCount > 0 ? s.pendingExtra(data.pendingCount) : ''}
              </dd>
            </div>
            <div>
              <dt className="text-muted-foreground">{s.firstLast}</dt>
              <dd className="font-medium">
                {data.firstDate ? `${formatDate(data.firstDate)} – ${formatDate(data.lastDate)}` : '—'}
              </dd>
            </div>
            <div>
              <dt className="text-muted-foreground">{s.net}</dt>
              <dd className="font-medium">{formatMoney(data.net, data.currency)}</dd>
            </div>
            <div>
              <dt className="text-muted-foreground">{s.credits}</dt>
              <dd className="font-medium">{formatMoney(data.credits, data.currency)}</dd>
            </div>
            <div>
              <dt className="text-muted-foreground">{s.debits}</dt>
              <dd className="font-medium">{formatMoney(data.debits, data.currency)}</dd>
            </div>
            {data.pendingCount > 0 && (
              <div>
                <dt className="text-muted-foreground">{s.pendingNotInTotals}</dt>
                <dd className="font-medium">{formatMoney(data.pendingNet, data.currency)}</dd>
              </div>
            )}
          </dl>
          <p className="text-xs text-muted-foreground">
            {s.imported(
              data.overall.bookedCount,
              data.overall.oldest
                ? { from: formatDate(data.overall.oldest), to: formatDate(data.overall.newest) }
                : null
            )}
          </p>
        </>
      )}
    </div>
  );
}
