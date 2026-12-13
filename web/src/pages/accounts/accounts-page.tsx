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
import { AccountEditor } from '@/pages/accounts/account-editor';
import { AccountSummary } from '@/pages/accounts/account-summary';

function holderNames(account: BankAccount) {
  if (account.holders.length === 0) return 'No holder yet';
  if (account.holders.length > 1) return account.holders.map((h) => h.name ?? 'Member').join(' & ');
  return account.holders[0].name ?? 'Member';
}

function AccountCard({ account }: { account: BankAccount }) {
  const [panel, setPanel] = useState<'none' | 'edit' | 'summary'>('none');

  return (
    <Card>
      <CardHeader>
        <CardTitle className="flex flex-wrap items-center gap-2">
          {accountLabel(account)}
          <Badge variant="secondary">{account.kind}</Badge>
          {!account.isActive && <Badge variant="outline">Inactive</Badge>}
          <Badge
            variant={
              account.connectionStatus === 'Active'
                ? 'secondary'
                : ['Expiring', 'RateLimited'].includes(account.connectionStatus)
                  ? 'outline'
                  : 'destructive'
            }
          >
            {connectionStatusText(account.connectionStatus)}
          </Badge>
        </CardTitle>
        <CardDescription>
          {account.bankName} · {account.ibanMasked ?? 'no IBAN'} · {holderNames(account)}
        </CardDescription>
      </CardHeader>
      <CardContent className="space-y-3">
        <div className="flex flex-wrap items-baseline gap-x-6 gap-y-1">
          <p className="text-xl font-semibold tabular-nums">
            {account.balance ? formatMoney(account.balance.amount, account.balance.currency) : 'No balance yet'}
            {account.kind === 'Card' && account.balance && account.balance.amount < 0 && (
              <span className="ml-2 text-xs font-normal text-muted-foreground">owed</span>
            )}
          </p>
          <p className="text-xs text-muted-foreground">
            {account.balance
              ? `${account.balance.type}${account.balance.referenceDate ? ` · ${formatDate(account.balance.referenceDate)}` : ''} · `
              : ''}
            last import {formatAgo(account.lastImportAt)}
          </p>
        </div>
        <div className="flex flex-wrap gap-2">
          <Button variant="outline" size="sm" onClick={() => setPanel(panel === 'summary' ? 'none' : 'summary')}>
            Monthly summary
          </Button>
          <Button variant="outline" size="sm" onClick={() => setPanel(panel === 'edit' ? 'none' : 'edit')}>
            Edit
          </Button>
          <Button variant="outline" size="sm" asChild>
            <Link to={`/transactions?accountId=${account.id}`}>Movements</Link>
          </Button>
          <Button variant="ghost" size="sm" asChild>
            <Link to={`/banks/${account.connectionId}`}>Connection</Link>
          </Button>
        </div>
        {panel === 'summary' && <AccountSummary accountId={account.id} />}
        {panel === 'edit' && <AccountEditor account={account} onDone={() => setPanel('none')} />}
      </CardContent>
    </Card>
  );
}

export function AccountsPage() {
  const { data, isPending, error } = useAccounts();
  const totals = data ? totalsByCurrency(data) : [];
  const groups = data ? groupByHolder(data) : [];

  return (
    <div className="space-y-6">
      <h1 className="text-2xl font-semibold tracking-tight">Accounts</h1>
      <ErrorNotice error={error} />
      {isPending && <Skeleton className="h-32 w-full" />}
      {data?.length === 0 && (
        <p className="text-sm text-muted-foreground">
          There are no accounts yet.{' '}
          <Link to="/banks/connect" className="underline">
            Connect a bank
          </Link>{' '}
          to import them.
        </p>
      )}

      {totals.length > 0 && (
        <section aria-label="Total balance" className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
          {totals.map((total) => (
            <Card key={total.currency} size="sm">
              <CardContent className="space-y-1">
                <p className="text-sm text-muted-foreground">Total in {total.currency}</p>
                <p className="text-2xl font-semibold tracking-tight tabular-nums">
                  {formatMoney(total.total, total.currency)}
                </p>
                <p className="text-xs text-muted-foreground">
                  {total.accounts} {total.accounts === 1 ? 'account' : 'accounts'} · the banks&apos; own balances, cards
                  that owe lower it
                </p>
              </CardContent>
            </Card>
          ))}
        </section>
      )}

      {groups.map((group) => {
        const subtotals = totalsByCurrency(group.accounts);
        return (
          <section key={group.key} aria-label={group.label} className="space-y-3">
            <div className="flex flex-wrap items-baseline justify-between gap-2">
              <h2 className="text-lg font-medium">{group.label}</h2>
              <p className="text-sm text-muted-foreground tabular-nums">
                {subtotals.map((t) => formatMoney(t.total, t.currency)).join(' · ')}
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
