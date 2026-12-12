import { useState } from 'react';
import { useSearchParams } from 'react-router';
import { ErrorNotice } from '@/components/error-notice';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Skeleton } from '@/components/ui/skeleton';
import { accountLabel, useAccounts } from '@/hooks/data/accounts';
import { useMembers } from '@/hooks/data/members';
import { pageSize, useTransactions, type TransactionFilters } from '@/hooks/data/transactions';
import { formatDate, formatMoney } from '@/lib/format';
import { TransactionDrawer } from '@/pages/transactions/transaction-drawer';

const statusLabel: Record<string, string> = { Pending: 'Pending', Superseded: 'Replaced', Cancelled: 'Cancelled' };

const selectClass = 'h-8 w-full rounded-lg border bg-background px-2 text-sm';

/** The movements of the whole family, newest first. Filters live in the address, so a filtered view can be reloaded or shared. */
export function TransactionsPage() {
  const [params, setParams] = useSearchParams();
  const { data: accounts } = useAccounts();
  const { data: members } = useMembers();
  const [opened, setOpened] = useState<string | null>(null);
  const [search, setSearch] = useState(params.get('q') ?? '');

  const filters: TransactionFilters = {
    accountId: params.get('accountId') ?? '',
    holderId: params.get('holderId') ?? '',
    from: params.get('from') ?? '',
    to: params.get('to') ?? '',
    q: params.get('q') ?? '',
    status: params.get('status') ?? '',
    flag: params.get('flag') ?? '',
    page: Math.max(1, Number(params.get('page') ?? 1) || 1)
  };
  const { data, isPending, error } = useTransactions(filters);

  function change(key: keyof TransactionFilters, value: string) {
    const next = new URLSearchParams(params);
    if (value) next.set(key, value);
    else next.delete(key);
    if (key !== 'page') next.delete('page');
    setParams(next, { replace: true });
  }

  const pages = data ? Math.max(1, Math.ceil(data.total / pageSize)) : 1;

  return (
    <div className="space-y-6">
      <h1 className="text-2xl font-semibold tracking-tight">Transactions</h1>

      <form
        className="grid gap-3 sm:grid-cols-3 lg:grid-cols-6"
        onSubmit={(event) => {
          event.preventDefault();
          change('q', search.trim());
        }}
      >
        <div className="space-y-1.5">
          <Label htmlFor="f-account">Account</Label>
          <select
            id="f-account"
            className={selectClass}
            value={filters.accountId}
            onChange={(e) => change('accountId', e.target.value)}
          >
            <option value="">All</option>
            {accounts?.map((a) => (
              <option key={a.id} value={a.id}>
                {accountLabel(a)}
              </option>
            ))}
          </select>
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="f-holder">Holder</Label>
          <select
            id="f-holder"
            className={selectClass}
            value={filters.holderId}
            onChange={(e) => change('holderId', e.target.value)}
          >
            <option value="">Everyone</option>
            {members?.map((m) => (
              <option key={m.userId} value={m.userId}>
                {m.isCurrent ? 'Me' : (m.displayName ?? m.email ?? 'Member')}
              </option>
            ))}
          </select>
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="f-status">Status</Label>
          <select
            id="f-status"
            className={selectClass}
            value={filters.status}
            onChange={(e) => change('status', e.target.value)}
          >
            <option value="">Any</option>
            <option value="Booked">Booked</option>
            <option value="Pending">Pending</option>
            <option value="Superseded">Replaced by a booked movement</option>
            <option value="Cancelled">Cancelled</option>
          </select>
          <label className="flex items-center gap-2 pt-1 text-sm">
            <input
              type="checkbox"
              checked={filters.flag === 'missing'}
              onChange={(e) => change('flag', e.target.checked ? 'missing' : '')}
            />
            Needs review
          </label>
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="f-from">From</Label>
          <Input id="f-from" type="date" value={filters.from} onChange={(e) => change('from', e.target.value)} />
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="f-to">To</Label>
          <Input id="f-to" type="date" value={filters.to} onChange={(e) => change('to', e.target.value)} />
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="f-q">Search</Label>
          <Input
            id="f-q"
            value={search}
            maxLength={100}
            onChange={(e) => setSearch(e.target.value)}
            placeholder="Counterparty or text"
          />
        </div>
      </form>

      <ErrorNotice error={error} />
      {isPending && <Skeleton className="h-48 w-full" />}
      {data && (
        <>
          <p className="text-sm text-muted-foreground">
            {data.total} movement{data.total === 1 ? '' : 's'}
          </p>
          <div className="overflow-x-auto">
            <table className="w-full text-sm">
              <thead>
                <tr className="border-b text-left text-muted-foreground">
                  <th className="py-2 pr-3 font-medium">Date</th>
                  <th className="py-2 pr-3 text-right font-medium">Amount</th>
                  <th className="py-2 pr-3 font-medium">Counterparty</th>
                  <th className="py-2 pr-3 font-medium">Description</th>
                  <th className="py-2 pr-3 font-medium">Account</th>
                  <th className="py-2 font-medium">Status</th>
                </tr>
              </thead>
              <tbody>
                {data.items.map((t) => (
                  <tr
                    key={t.id}
                    tabIndex={0}
                    onClick={() => setOpened(t.id)}
                    onKeyDown={(event) => event.key === 'Enter' && setOpened(t.id)}
                    className="cursor-pointer border-b hover:bg-muted/50 focus-visible:bg-muted/50"
                  >
                    <td className="py-2 pr-3 whitespace-nowrap">{formatDate(t.bookingDate)}</td>
                    <td
                      className={`py-2 pr-3 text-right whitespace-nowrap tabular-nums ${t.amount < 0 ? '' : 'text-emerald-700'}`}
                    >
                      {formatMoney(t.amount, t.currency)}
                    </td>
                    <td className="max-w-40 truncate py-2 pr-3">{t.counterpartyName}</td>
                    <td className="max-w-56 truncate py-2 pr-3">{t.description}</td>
                    <td className="max-w-32 truncate py-2 pr-3">{t.accountName}</td>
                    <td className="space-x-1 py-2 whitespace-nowrap">
                      {t.status !== 'Booked' && <Badge variant="outline">{statusLabel[t.status]}</Badge>}
                      {t.missingFromSource && <Badge variant="destructive">Review</Badge>}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {data.items.length === 0 && <p className="text-sm text-muted-foreground">Nothing matches these filters.</p>}
          <div className="flex items-center justify-between gap-2">
            <Button
              variant="outline"
              size="sm"
              disabled={filters.page <= 1}
              onClick={() => change('page', String(filters.page - 1))}
            >
              Previous
            </Button>
            <span className="text-sm text-muted-foreground">
              Page {filters.page} of {pages}
            </span>
            <Button
              variant="outline"
              size="sm"
              disabled={filters.page >= pages}
              onClick={() => change('page', String(filters.page + 1))}
            >
              Next
            </Button>
          </div>
        </>
      )}
      {opened && <TransactionDrawer id={opened} onClose={() => setOpened(null)} />}
    </div>
  );
}
