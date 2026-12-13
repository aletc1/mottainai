import { useState } from 'react';
import { useSearchParams } from 'react-router';
import { ErrorNotice } from '@/components/error-notice';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Skeleton } from '@/components/ui/skeleton';
import { TreeSelect } from '@/components/tree-select';
import type { TransactionFilterBody } from '@/hooks/data/changeSets';
import { accountLabel, useAccounts } from '@/hooks/data/accounts';
import { useMembers } from '@/hooks/data/members';
import { useTree } from '@/hooks/data/trees';
import { pageSize, useTransactions, type TransactionFilters } from '@/hooks/data/transactions';
import { activeChips } from '@/lib/filter-chips';
import { formatDate, formatMoney } from '@/lib/format';
import { movementTypes } from '@/pages/rules/rule-model';
import { BulkChangeDialog } from '@/pages/transactions/bulk-change-dialog';
import { FilterChips } from '@/pages/transactions/filter-chips';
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
  const { data: categories } = useTree('categories');
  const { data: tags } = useTree('tags');
  const [selected, setSelected] = useState<Set<string>>(new Set());
  const [bulk, setBulk] = useState<'selected' | 'filter' | null>(null);

  const filters: TransactionFilters = {
    accountId: params.get('accountId') ?? '',
    holderId: params.get('holderId') ?? '',
    joint: params.get('joint') ?? '',
    from: params.get('from') ?? '',
    to: params.get('to') ?? '',
    q: params.get('q') ?? '',
    status: params.get('status') ?? '',
    flag: params.get('flag') ?? '',
    categoryId: params.get('categoryId') ?? '',
    uncategorised: params.get('uncategorised') ?? '',
    tagId: params.get('tagId') ?? '',
    minAmount: params.get('minAmount') ?? '',
    maxAmount: params.get('maxAmount') ?? '',
    sign: params.get('sign') ?? '',
    movementType: params.get('movementType') ?? '',
    sort: params.get('sort') ?? '',
    ascending: params.get('ascending') ?? '',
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

  // The same filter, as the bulk change takes it ("change everything that matches").
  const filterBody: TransactionFilterBody = {
    text: filters.q || undefined,
    from: filters.from || undefined,
    to: filters.to || undefined,
    accountId: filters.accountId || undefined,
    holderId: filters.holderId || undefined,
    joint: filters.joint === 'true' || undefined,
    categoryId: filters.categoryId || undefined,
    uncategorised: filters.uncategorised === 'true' || undefined,
    tagId: filters.tagId || undefined,
    minAmount: filters.minAmount === '' ? undefined : Number(filters.minAmount),
    maxAmount: filters.maxAmount === '' ? undefined : Number(filters.maxAmount),
    sign: filters.sign || undefined,
    movementType: filters.movementType || undefined,
    status: filters.status || undefined,
    missingFromSource: filters.flag === 'missing' || undefined
  };
  const rows = data?.items ?? [];
  const allOnPage = rows.length > 0 && rows.every((t) => selected.has(t.id));
  function toggle(id: string) {
    setSelected((current) => {
      const next = new Set(current);
      if (next.has(id)) next.delete(id);
      else next.add(id);
      return next;
    });
  }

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
            value={filters.joint === 'true' ? 'joint' : filters.holderId}
            onChange={(e) => {
              const next = new URLSearchParams(params);
              next.delete('page');
              next.delete('holderId');
              next.delete('joint');
              if (e.target.value === 'joint') next.set('joint', 'true');
              else if (e.target.value) next.set('holderId', e.target.value);
              setParams(next, { replace: true });
            }}
          >
            <option value="">Everyone</option>
            {members?.map((m) => (
              <option key={m.userId} value={m.userId}>
                {m.isCurrent ? 'Me' : (m.displayName ?? m.email ?? 'Member')}
              </option>
            ))}
            <option value="joint">Joint accounts</option>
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

      <div className="grid gap-3 sm:grid-cols-3 lg:grid-cols-6">
        <div className="space-y-1.5">
          <Label htmlFor="f-category">Category</Label>
          <TreeSelect
            id="f-category"
            nodes={categories}
            value={filters.categoryId}
            onChange={(v) => change('categoryId', v)}
            emptyLabel="Any"
          />
          <label className="flex items-center gap-2 pt-1 text-sm">
            <input
              type="checkbox"
              checked={filters.uncategorised === 'true'}
              onChange={(e) => change('uncategorised', e.target.checked ? 'true' : '')}
            />
            Uncategorised
          </label>
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="f-tag">Tag</Label>
          <TreeSelect
            id="f-tag"
            nodes={tags}
            value={filters.tagId}
            onChange={(v) => change('tagId', v)}
            emptyLabel="Any"
          />
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="f-sign">Direction</Label>
          <select
            id="f-sign"
            className={selectClass}
            value={filters.sign}
            onChange={(e) => change('sign', e.target.value)}
          >
            <option value="">Any</option>
            <option value="debit">Money out</option>
            <option value="credit">Money in</option>
          </select>
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="f-type">Type</Label>
          <select
            id="f-type"
            className={selectClass}
            value={filters.movementType}
            onChange={(e) => change('movementType', e.target.value)}
          >
            <option value="">Any</option>
            <option value="Unknown">Unknown</option>
            {movementTypes.map((t) => (
              <option key={t} value={t}>
                {t}
              </option>
            ))}
          </select>
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="f-min">Amount from</Label>
          <Input
            id="f-min"
            type="number"
            value={filters.minAmount}
            onChange={(e) => change('minAmount', e.target.value)}
          />
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="f-max">Amount to</Label>
          <Input
            id="f-max"
            type="number"
            value={filters.maxAmount}
            onChange={(e) => change('maxAmount', e.target.value)}
          />
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="f-sort">Sort by</Label>
          <select
            id="f-sort"
            className={selectClass}
            value={`${filters.sort || 'date'}-${filters.ascending === 'true' ? 'asc' : 'desc'}`}
            onChange={(e) => {
              const [sort, direction] = e.target.value.split('-');
              const next = new URLSearchParams(params);
              next.delete('page');
              if (sort === 'date') next.delete('sort');
              else next.set('sort', sort);
              if (direction === 'asc') next.set('ascending', 'true');
              else next.delete('ascending');
              setParams(next, { replace: true });
            }}
          >
            <option value="date-desc">Newest first</option>
            <option value="date-asc">Oldest first</option>
            <option value="amount-asc">Amount, most spent first</option>
            <option value="amount-desc">Amount, most received first</option>
          </select>
        </div>
      </div>

      <FilterChips
        chips={activeChips(filters, { categories, tags, members })}
        onClear={(key) => {
          const next = new URLSearchParams(params);
          next.delete('page');
          next.delete(key);
          if (key === 'from') next.delete('to');
          if (key === 'q') setSearch('');
          setParams(next, { replace: true });
        }}
      />
      {filters.holderId && (
        <p className="text-sm text-muted-foreground">
          A person&apos;s movements include everything in the accounts they hold, joint accounts in full; the dashboard
          counts their share of each.
        </p>
      )}

      <ErrorNotice error={error} />
      {isPending && <Skeleton className="h-48 w-full" />}
      {data && (
        <>
          <div className="flex flex-wrap items-center gap-2">
            <p className="text-sm text-muted-foreground">
              {data.total} movement{data.total === 1 ? '' : 's'}
              {selected.size > 0 && ` · ${selected.size} selected`}
            </p>
            {selected.size > 0 && (
              <>
                <Button size="sm" onClick={() => setBulk('selected')}>
                  Change {selected.size} selected…
                </Button>
                <Button size="sm" variant="ghost" onClick={() => setSelected(new Set())}>
                  Clear selection
                </Button>
              </>
            )}
            {data.total > 0 && (
              <Button size="sm" variant="outline" onClick={() => setBulk('filter')}>
                Change all {data.total} that match…
              </Button>
            )}
          </div>
          <ul className="space-y-2 sm:hidden" aria-label="Movements">
            {data.items.map((t) => (
              <li key={t.id} className="flex items-start gap-3 rounded-lg border p-3">
                <input
                  type="checkbox"
                  className="mt-1"
                  aria-label="Select movement"
                  checked={selected.has(t.id)}
                  onChange={() => toggle(t.id)}
                />
                <button type="button" onClick={() => setOpened(t.id)} className="min-w-0 flex-1 space-y-0.5 text-left">
                  <span className="flex items-baseline justify-between gap-3">
                    <span className="truncate text-sm font-medium">{t.counterpartyName ?? t.description ?? '—'}</span>
                    <span
                      className={`shrink-0 text-sm font-medium tabular-nums ${t.amount < 0 ? 'text-destructive' : 'text-emerald-700 dark:text-emerald-400'}`}
                    >
                      {formatMoney(t.amount, t.currency)}
                    </span>
                  </span>
                  <span className="block truncate text-xs text-muted-foreground">
                    {formatDate(t.bookingDate)} · {t.accountName}
                  </span>
                  <span className={`block truncate text-xs ${t.categoryPath ? '' : 'text-muted-foreground'}`}>
                    {t.categoryPath ?? 'Uncategorised'}
                  </span>
                  {(t.status !== 'Booked' || t.missingFromSource) && (
                    <span className="flex gap-1 pt-0.5">
                      {t.status !== 'Booked' && <Badge variant="outline">{statusLabel[t.status]}</Badge>}
                      {t.missingFromSource && <Badge variant="destructive">Review</Badge>}
                    </span>
                  )}
                </button>
              </li>
            ))}
          </ul>
          <div className="hidden overflow-x-auto sm:block">
            <table className="w-full text-sm">
              <thead>
                <tr className="border-b text-left text-muted-foreground">
                  <th className="py-2 pr-2">
                    <input
                      type="checkbox"
                      aria-label="Select this page"
                      checked={allOnPage}
                      onChange={(e) =>
                        setSelected((current) => {
                          const next = new Set(current);
                          for (const t of rows) {
                            if (e.target.checked) next.add(t.id);
                            else next.delete(t.id);
                          }
                          return next;
                        })
                      }
                    />
                  </th>
                  <th className="py-2 pr-3 font-medium">Date</th>
                  <th className="py-2 pr-3 text-right font-medium">Amount</th>
                  <th className="py-2 pr-3 font-medium">Counterparty</th>
                  <th className="py-2 pr-3 font-medium">Description</th>
                  <th className="py-2 pr-3 font-medium">Category</th>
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
                    <td className="py-2 pr-2" onClick={(event) => event.stopPropagation()}>
                      <input
                        type="checkbox"
                        aria-label="Select movement"
                        checked={selected.has(t.id)}
                        onChange={() => toggle(t.id)}
                      />
                    </td>
                    <td className="py-2 pr-3 whitespace-nowrap">{formatDate(t.bookingDate)}</td>
                    <td
                      className={`py-2 pr-3 text-right whitespace-nowrap tabular-nums ${t.amount < 0 ? 'text-destructive' : 'text-emerald-700 dark:text-emerald-400'}`}
                    >
                      {formatMoney(t.amount, t.currency)}
                    </td>
                    <td className="max-w-40 truncate py-2 pr-3">{t.counterpartyName}</td>
                    <td className="max-w-56 truncate py-2 pr-3">{t.description}</td>
                    <td className="max-w-48 py-2 pr-3">
                      <span className={`block truncate ${t.categoryPath ? '' : 'text-muted-foreground'}`}>
                        {t.categoryPath ?? 'Uncategorised'}
                      </span>
                      {t.tags.length > 0 && (
                        <span className="block truncate text-xs text-muted-foreground">
                          {t.tags.map((x) => x.path).join(', ')}
                        </span>
                      )}
                    </td>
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
      {bulk && data && (
        <BulkChangeDialog
          ids={bulk === 'selected' ? [...selected] : undefined}
          filter={bulk === 'filter' ? filterBody : undefined}
          count={bulk === 'selected' ? selected.size : data.total}
          onClose={() => {
            setBulk(null);
            setSelected(new Set());
          }}
        />
      )}
      {opened && <TransactionDrawer id={opened} onClose={() => setOpened(null)} />}
    </div>
  );
}
