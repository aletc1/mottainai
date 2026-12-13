import { Link } from 'react-router';
import { Badge } from '@/components/ui/badge';
import { accountLabel, useAccounts } from '@/hooks/data/accounts';
import { useBankConnections } from '@/hooks/data/banks';
import { totalsByCurrency } from '@/lib/accounts';
import { formatAgo, formatMoney } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';
import { ConnectionStatusBadge } from '@/pages/banks/connection-status';

/**
 * The banks and how they are doing, from the S7 statuses (what needs a person is also in the banner above), with each bank's accounts and the balance the bank
 * reports for them, and the total per currency: what the family has right now, apart from the period the page is about.
 */
export function ConnectionsCard() {
  const { data, isPending, error } = useBankConnections();
  const { data: accounts } = useAccounts();
  const t = useT();
  const c = t.home.connections;

  if (isPending) return <p className="text-sm text-muted-foreground">{c.loading}</p>;
  if (error) return <p className="text-sm text-muted-foreground">{c.loadError}</p>;
  if (data.length === 0) {
    return (
      <p className="text-sm text-muted-foreground">
        {c.none}{' '}
        <Link to="/banks" className="underline underline-offset-4">
          {c.connectOne}
        </Link>
        .
      </p>
    );
  }

  const last =
    data
      .map((x) => x.lastSyncAt)
      .filter((v): v is string => !!v)
      .sort()
      .at(-1) ?? null;
  const totals = accounts ? totalsByCurrency(accounts) : [];
  return (
    <div className="space-y-3">
      {totals.length > 0 && (
        <dl className="grid gap-2 sm:grid-cols-2 lg:grid-cols-3">
          {totals.map((total) => (
            <div key={total.currency}>
              <dt className="text-sm text-muted-foreground">{t.accounts.totalIn(total.currency)}</dt>
              <dd className="text-xl font-semibold tabular-nums">{formatMoney(total.total, total.currency)}</dd>
            </div>
          ))}
        </dl>
      )}
      <p className="text-sm text-muted-foreground">{c.lastSync(formatAgo(last))}</p>
      <ul className="space-y-3">
        {data.map((connection) => {
          const own = (accounts ?? []).filter((a) => a.connectionId === connection.id);
          return (
            <li key={connection.id} className="space-y-1.5">
              <div className="flex items-center justify-between gap-2 text-sm">
                <Link to={`/banks/${connection.id}`} className="truncate font-medium hover:underline">
                  {connection.aspspName}
                </Link>
                {connection.status === 'Active' ? (
                  <Badge variant="secondary">{c.active}</Badge>
                ) : (
                  <ConnectionStatusBadge connection={connection} />
                )}
              </div>
              {own.length > 0 && (
                <ul className="space-y-1 border-l pl-3">
                  {own.map((account) => (
                    <li key={account.id} className="flex items-baseline justify-between gap-3 text-sm">
                      <span className={account.isActive ? 'truncate' : 'truncate text-muted-foreground'}>
                        {accountLabel(account)}
                        {account.ibanMasked && (
                          <span className="ml-2 text-xs text-muted-foreground">{account.ibanMasked}</span>
                        )}
                        {!account.isActive && <span className="ml-2 text-xs">{t.accounts.inactive}</span>}
                      </span>
                      <span className="shrink-0 tabular-nums">
                        {account.balance ? (
                          <>
                            {formatMoney(account.balance.amount, account.balance.currency)}
                            {account.kind === 'Card' && account.balance.amount < 0 && (
                              <span className="ml-1 text-xs text-muted-foreground">{t.accounts.owed}</span>
                            )}
                          </>
                        ) : (
                          <span className="text-xs text-muted-foreground">{t.accounts.noBalanceYet}</span>
                        )}
                      </span>
                    </li>
                  ))}
                </ul>
              )}
            </li>
          );
        })}
      </ul>
      <Link to="/accounts" className="inline-block text-sm underline underline-offset-4">
        {c.allAccounts}
      </Link>
    </div>
  );
}
