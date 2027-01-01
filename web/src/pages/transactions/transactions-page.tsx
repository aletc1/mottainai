import { parseNature } from '@/lib/nature';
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
import { useT } from '@/lib/i18n/use-t';
import { movementTypes } from '@/pages/rules/rule-model';
import { BulkChangeDialog } from '@/pages/transactions/bulk-change-dialog';
import { FilterChips } from '@/pages/transactions/filter-chips';
import { TransactionDrawer } from '@/pages/transactions/transaction-drawer';

const selectClass = 'h-8 w-full rounded-lg border bg-background px-2 text-sm';

/** The movements of the whole family, newest first. Filters live in the address, so a filtered view can be reloaded or shared. */
export function TransactionsPage() {
  const t = useT();
  const f = t.transactions.filters;
  const c = t.transactions.columns;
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
    nature: parseNature(params.get('nature')),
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
    nature: filters.nature || undefined,
    status: filters.status || undefined,
    missingFromSource: filters.flag === 'missing' || undefined
  };
  const rows = data?.items ?? [];
  const allOnPage = rows.length > 0 && rows.every((tx) => selected.has(tx.id));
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
      <h1 className="text-2xl font-semibold tracking-tight">{t.transactions.title}</h1>

      <form
        className="grid gap-3 sm:grid-cols-3 lg:grid-cols-6"
        onSubmit={(event) => {
          event.preventDefault();
          change('q', search.trim());
        }}
      >
        <div className="space-y-1.5">
          <Label htmlFor="f-account">{f.account}</Label>
          <select
            id="f-account"
            className={selectClass}
            value={filters.accountId}
            onChange={(e) => change('accountId', e.target.value)}
          >
            <option value="">{f.all}</option>
            {accounts?.map((a) => (
              <option key={a.id} value={a.id}>
                {accountLabel(a)}
              </option>
            ))}
          </select>
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="f-holder">{f.holder}</Label>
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
            <option value="">{f.everyone}</option>
            {members?.map((m) => (
              <option key={m.userId} value={m.userId}>
                {m.isCurrent ? f.me : (m.displayName ?? m.email ?? f.member)}
              </option>
            ))}
            <option value="joint">{f.joint}</option>
          </select>
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="f-status">{f.status}</Label>
          <select
            id="f-status"
            className={selectClass}
            value={filters.status}
            onChange={(e) => change('status', e.target.value)}
          >
            <option value="">{f.any}</option>
            <option value="Booked">{t.transactions.status.Booked}</option>
            <option value="Pending">{t.transactions.status.Pending}</option>
            <option value="Superseded">{f.superseded}</option>
            <option value="Cancelled">{t.transactions.status.Cancelled}</option>
          </select>
          <label className="flex items-center gap-2 pt-1 text-sm">
            <input
              type="checkbox"
              checked={filters.flag === 'missing'}
              onChange={(e) => change('flag', e.target.checked ? 'missing' : '')}
            />
            {f.needsReview}
          </label>
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="f-from">{f.from}</Label>
          <Input id="f-from" type="date" value={filters.from} onChange={(e) => change('from', e.target.value)} />
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="f-to">{f.to}</Label>
          <Input id="f-to" type="date" value={filters.to} onChange={(e) => change('to', e.target.value)} />
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="f-q">{f.search}</Label>
          <Input
            id="f-q"
            value={search}
            maxLength={100}
            onChange={(e) => setSearch(e.target.value)}
            placeholder={f.searchPlaceholder}
          />
        </div>
      </form>

      <div className="grid gap-3 sm:grid-cols-3 lg:grid-cols-6">
        <div className="space-y-1.5">
          <Label htmlFor="f-category">{f.category}</Label>
          <TreeSelect
            id="f-category"
            nodes={categories}
            value={filters.categoryId}
            onChange={(v) => change('categoryId', v)}
            emptyLabel={f.any}
          />
          <label className="flex items-center gap-2 pt-1 text-sm">
            <input
              type="checkbox"
              checked={filters.uncategorised === 'true'}
              onChange={(e) => change('uncategorised', e.target.checked ? 'true' : '')}
            />
            {t.transactions.uncategorised}
          </label>
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="f-tag">{f.tag}</Label>
          <TreeSelect
            id="f-tag"
            nodes={tags}
            value={filters.tagId}
            onChange={(v) => change('tagId', v)}
            emptyLabel={f.any}
          />
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="f-sign">{f.direction}</Label>
          <select
            id="f-sign"
            className={selectClass}
            value={filters.sign}
            onChange={(e) => change('sign', e.target.value)}
          >
            <option value="">{f.any}</option>
            <option value="debit">{f.moneyOut}</option>
            <option value="credit">{f.moneyIn}</option>
          </select>
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="f-type">{f.type}</Label>
          <select
            id="f-type"
            className={selectClass}
            value={filters.movementType}
            onChange={(e) => change('movementType', e.target.value)}
          >
            <option value="">{f.any}</option>
            <option value="Unknown">{t.transactions.movementTypes.Unknown}</option>
            {movementTypes.map((mt) => (
              <option key={mt} value={mt}>
                {t.transactions.movementTypes[mt] ?? mt}
              </option>
            ))}
          </select>
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="f-min">{f.amountFrom}</Label>
          <Input
            id="f-min"
            type="number"
            value={filters.minAmount}
            onChange={(e) => change('minAmount', e.target.value)}
          />
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="f-max">{f.amountTo}</Label>
          <Input
            id="f-max"
            type="number"
            value={filters.maxAmount}
            onChange={(e) => change('maxAmount', e.target.value)}
          />
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="f-sort">{f.sortBy}</Label>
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
            <option value="date-desc">{f.newestFirst}</option>
            <option value="date-asc">{f.oldestFirst}</option>
            <option value="amount-asc">{f.amountMostSpent}</option>
            <option value="amount-desc">{f.amountMostReceived}</option>
          </select>
        </div>
      </div>

      <FilterChips
        chips={activeChips(filters, { categories, tags, members }, t)}
        onClear={(key) => {
          const next = new URLSearchParams(params);
          next.delete('page');
          next.delete(key);
          if (key === 'from') next.delete('to');
          if (key === 'q') setSearch('');
          setParams(next, { replace: true });
        }}
      />
      {filters.holderId && <p className="text-sm text-muted-foreground">{t.transactions.holderNote}</p>}

      <ErrorNotice error={error} />
      {isPending && <Skeleton className="h-48 w-full" />}
      {data && (
        <>
          <div className="flex flex-wrap items-center gap-2">
            <p className="text-sm text-muted-foreground">
              {t.transactions.count(data.total)}
              {selected.size > 0 && t.transactions.selectedSuffix(selected.size)}
            </p>
            {selected.size > 0 && (
              <>
                <Button size="sm" onClick={() => setBulk('selected')}>
                  {t.transactions.changeSelected(selected.size)}
                </Button>
                <Button size="sm" variant="ghost" onClick={() => setSelected(new Set())}>
                  {t.transactions.clearSelection}
                </Button>
              </>
            )}
            {data.total > 0 && (
              <Button size="sm" variant="outline" onClick={() => setBulk('filter')}>
                {t.transactions.changeAllMatching(data.total)}
              </Button>
            )}
          </div>
          <ul className="space-y-2 sm:hidden" aria-label={t.transactions.movementsList}>
            {data.items.map((tx) => (
              <li key={tx.id} className="flex items-start gap-3 rounded-lg border p-3">
                <input
                  type="checkbox"
                  className="mt-1"
                  aria-label={t.transactions.selectMovement}
                  checked={selected.has(tx.id)}
                  onChange={() => toggle(tx.id)}
                />
                <button type="button" onClick={() => setOpened(tx.id)} className="min-w-0 flex-1 space-y-0.5 text-left">
                  <span className="flex items-baseline justify-between gap-3">
                    <span className="truncate text-sm font-medium">{tx.counterpartyName ?? tx.description ?? '—'}</span>
                    <span
                      className={`shrink-0 text-sm font-medium tabular-nums ${tx.amount < 0 ? 'text-destructive' : 'text-emerald-700 dark:text-emerald-400'}`}
                    >
                      {formatMoney(tx.amount, tx.currency)}
                    </span>
                  </span>
                  <span className="block truncate text-xs text-muted-foreground">
                    {formatDate(tx.bookingDate)} · {tx.accountName}
                  </span>
                  <span className={`block truncate text-xs ${tx.categoryPath ? '' : 'text-muted-foreground'}`}>
                    {tx.categoryPath ?? t.transactions.uncategorised}
                  </span>
                  {(tx.status !== 'Booked' || tx.missingFromSource || tx.cardAccountId) && (
                    <span className="flex gap-1 pt-0.5">
                      {tx.status !== 'Booked' && <Badge variant="outline">{t.transactions.status[tx.status]}</Badge>}
                      {tx.missingFromSource && <Badge variant="destructive">{t.transactions.review}</Badge>}
                      {tx.cardAccountId && <Badge variant="outline">{t.cards.billed}</Badge>}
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
                      aria-label={t.transactions.selectPage}
                      checked={allOnPage}
                      onChange={(e) =>
                        setSelected((current) => {
                          const next = new Set(current);
                          for (const tx of rows) {
                            if (e.target.checked) next.add(tx.id);
                            else next.delete(tx.id);
                          }
                          return next;
                        })
                      }
                    />
                  </th>
                  <th className="py-2 pr-3 font-medium">{c.date}</th>
                  <th className="py-2 pr-3 text-right font-medium">{c.amount}</th>
                  <th className="py-2 pr-3 font-medium">{c.counterparty}</th>
                  <th className="py-2 pr-3 font-medium">{c.description}</th>
                  <th className="py-2 pr-3 font-medium">{c.category}</th>
                  <th className="py-2 pr-3 font-medium">{c.account}</th>
                  <th className="py-2 font-medium">{c.status}</th>
                </tr>
              </thead>
              <tbody>
                {data.items.map((tx) => (
                  <tr
                    key={tx.id}
                    tabIndex={0}
                    onClick={() => setOpened(tx.id)}
                    onKeyDown={(event) => event.key === 'Enter' && setOpened(tx.id)}
                    className="cursor-pointer border-b hover:bg-muted/50 focus-visible:bg-muted/50"
                  >
                    <td className="py-2 pr-2" onClick={(event) => event.stopPropagation()}>
                      <input
                        type="checkbox"
                        aria-label={t.transactions.selectMovement}
                        checked={selected.has(tx.id)}
                        onChange={() => toggle(tx.id)}
                      />
                    </td>
                    <td className="py-2 pr-3 whitespace-nowrap">{formatDate(tx.bookingDate)}</td>
                    <td
                      className={`py-2 pr-3 text-right whitespace-nowrap tabular-nums ${tx.amount < 0 ? 'text-destructive' : 'text-emerald-700 dark:text-emerald-400'}`}
                    >
                      {formatMoney(tx.amount, tx.currency)}
                    </td>
                    <td className="max-w-40 truncate py-2 pr-3">{tx.counterpartyName}</td>
                    <td className="max-w-56 truncate py-2 pr-3">{tx.description}</td>
                    <td className="max-w-48 py-2 pr-3">
                      <span className={`block truncate ${tx.categoryPath ? '' : 'text-muted-foreground'}`}>
                        {tx.categoryPath ?? t.transactions.uncategorised}
                      </span>
                      {tx.tags.length > 0 && (
                        <span className="block truncate text-xs text-muted-foreground">
                          {tx.tags.map((x) => x.path).join(', ')}
                        </span>
                      )}
                    </td>
                    <td className="max-w-32 truncate py-2 pr-3">{tx.accountName}</td>
                    <td className="space-x-1 py-2 whitespace-nowrap">
                      {tx.status !== 'Booked' && <Badge variant="outline">{t.transactions.status[tx.status]}</Badge>}
                      {tx.missingFromSource && <Badge variant="destructive">{t.transactions.review}</Badge>}
                      {tx.cardAccountId && <Badge variant="outline">{t.cards.billed}</Badge>}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {data.items.length === 0 && <p className="text-sm text-muted-foreground">{t.transactions.noMatches}</p>}
          <div className="flex items-center justify-between gap-2">
            <Button
              variant="outline"
              size="sm"
              disabled={filters.page <= 1}
              onClick={() => change('page', String(filters.page - 1))}
            >
              {t.transactions.previous}
            </Button>
            <span className="text-sm text-muted-foreground">{t.transactions.page(filters.page, pages)}</span>
            <Button
              variant="outline"
              size="sm"
              disabled={filters.page >= pages}
              onClick={() => change('page', String(filters.page + 1))}
            >
              {t.transactions.next}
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
