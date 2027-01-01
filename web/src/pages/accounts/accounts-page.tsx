import { useState } from 'react';
import { Link } from 'react-router';
import { ErrorNotice } from '@/components/error-notice';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { accountLabel, useAccounts, type BankAccount } from '@/hooks/data/accounts';
import { connectionStatusText, groupByHolder, totalsByCurrency } from '@/lib/accounts';
import { formatAgo, formatDate, formatMoney } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';
import type { Messages } from '@/lib/i18n/messages';
import { AccountEditor } from '@/pages/accounts/account-editor';
import { AccountSummary } from '@/pages/accounts/account-summary';
import { AddCard } from '@/pages/cards/add-card';

function holderNames(account: BankAccount, t: Messages) {
  if (account.holders.length === 0) return t.accounts.noHolderYet;
  if (account.holders.length > 1) return account.holders.map((h) => h.name ?? t.accounts.member).join(' & ');
  return account.holders[0].name ?? t.accounts.member;
}

function AccountCard({ account }: { account: BankAccount }) {
  const t = useT();
  const [panel, setPanel] = useState<'none' | 'edit' | 'summary'>('none');

  return (
    <Card>
      <CardHeader>
        <CardTitle className="flex flex-wrap items-center gap-2">
          {accountLabel(account)}
          <Badge variant="secondary">{t.accounts.kinds[account.kind] ?? account.kind}</Badge>
          {!account.isActive && <Badge variant="outline">{t.accounts.inactive}</Badge>}
          <Badge
            variant={
              account.connectionStatus === 'Active' || account.connectionStatus === 'Imported'
                ? 'secondary'
                : ['Expiring', 'RateLimited'].includes(account.connectionStatus)
                  ? 'outline'
                  : 'destructive'
            }
          >
            {account.connectionId === null ? t.cards.fromFiles : connectionStatusText(account.connectionStatus, t)}
          </Badge>
        </CardTitle>
        <CardDescription>
          {account.bankName} · {account.ibanMasked ?? t.accounts.noIban} · {holderNames(account, t)}
        </CardDescription>
      </CardHeader>
      <CardContent className="space-y-3">
        <div className="flex flex-wrap items-baseline gap-x-6 gap-y-1">
          <p className="text-xl font-semibold tabular-nums">
            {account.balance
              ? formatMoney(account.balance.amount, account.balance.currency)
              : account.connectionId === null
                ? null
                : t.accounts.noBalanceYet}
            {account.kind === 'Card' && account.balance && account.balance.amount < 0 && (
              <span className="ml-2 text-xs font-normal text-muted-foreground">{t.accounts.owed}</span>
            )}
          </p>
          <p className="text-xs text-muted-foreground">
            {account.balance
              ? `${account.balance.type}${account.balance.referenceDate ? ` · ${formatDate(account.balance.referenceDate)}` : ''} · `
              : ''}
            {account.connectionId !== null && t.accounts.lastImport(formatAgo(account.lastImportAt))}
          </p>
        </div>
        <div className="flex flex-wrap gap-2">
          {account.connectionId === null && (
            <Button size="sm" asChild>
              <Link to={`/cards/${account.id}`}>{t.cards.open}</Link>
            </Button>
          )}
          <Button variant="outline" size="sm" onClick={() => setPanel(panel === 'summary' ? 'none' : 'summary')}>
            {t.accounts.monthlySummary}
          </Button>
          <Button variant="outline" size="sm" onClick={() => setPanel(panel === 'edit' ? 'none' : 'edit')}>
            {t.accounts.edit}
          </Button>
          <Button variant="outline" size="sm" asChild>
            <Link to={`/transactions?accountId=${account.id}`}>{t.accounts.movements}</Link>
          </Button>
          {account.connectionId !== null && (
            <Button variant="ghost" size="sm" asChild>
              <Link to={`/banks/${account.connectionId}`}>{t.accounts.connection}</Link>
            </Button>
          )}
        </div>
        {panel === 'summary' && <AccountSummary accountId={account.id} />}
        {panel === 'edit' && <AccountEditor account={account} onDone={() => setPanel('none')} />}
      </CardContent>
    </Card>
  );
}

export function AccountsPage() {
  const t = useT();
  const { data, isPending, error } = useAccounts();
  const totals = data ? totalsByCurrency(data) : [];
  const groups = data ? groupByHolder(data, t) : [];

  return (
    <div className="space-y-6">
      <h1 className="text-2xl font-semibold tracking-tight">{t.accounts.title}</h1>
      <ErrorNotice error={error} />
      {isPending && <Skeleton className="h-32 w-full" />}
      {data?.length === 0 && (
        <p className="text-sm text-muted-foreground">
          {t.accounts.empty.before}{' '}
          <Link to="/banks/connect" className="underline">
            {t.accounts.empty.connect}
          </Link>{' '}
          {t.accounts.empty.after}
        </p>
      )}

      {totals.length > 0 && (
        <section aria-label={t.accounts.totalBalance} className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
          {totals.map((total) => (
            <Card key={total.currency} size="sm">
              <CardContent className="space-y-1">
                <p className="text-sm text-muted-foreground">{t.accounts.totalIn(total.currency)}</p>
                <p className="text-2xl font-semibold tracking-tight tabular-nums">
                  {formatMoney(total.total, total.currency)}
                </p>
                <p className="text-xs text-muted-foreground">{t.accounts.totalNote(total.accounts)}</p>
              </CardContent>
            </Card>
          ))}
        </section>
      )}

      {data && <AddCard accounts={data} />}

      {groups.map((group) => {
        const subtotals = totalsByCurrency(group.accounts);
        return (
          <section key={group.key} aria-label={group.label} className="space-y-3">
            <div className="flex flex-wrap items-baseline justify-between gap-2">
              <h2 className="text-lg font-medium">{group.label}</h2>
              <p className="text-sm text-muted-foreground tabular-nums">
                {subtotals.map((x) => formatMoney(x.total, x.currency)).join(' · ')}
              </p>
            </div>
            {group.accounts.map((account) => (
              <AccountCard key={account.id} account={account} />
            ))}
          </section>
        );
      })}
    </div>
  );
}
