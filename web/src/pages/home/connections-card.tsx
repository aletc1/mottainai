import { Link } from 'react-router';
import { Badge } from '@/components/ui/badge';
import { accountLabel, useAccounts } from '@/hooks/data/accounts';
import { useBankConnections } from '@/hooks/data/banks';
import { totalsByCurrency } from '@/lib/accounts';
import { amountTone, formatAgo, formatMoney } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';
import { cn } from '@/lib/utils';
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
      <table className="w-full text-sm">
        <caption className="sr-only">{c.caption}</caption>
        <thead className="sr-only">
          <tr>
            <th scope="col">{c.account}</th>
            <th scope="col">{c.balance}</th>
          </tr>
        </thead>
        {data.map((connection) => {
          const own = (accounts ?? []).filter((a) => a.connectionId === connection.id);
          return (
            <tbody key={connection.id} className="border-b last:border-b-0">
              <tr className="bg-muted/40">
                <th scope="colgroup" colSpan={2} className="py-1.5 pr-2 pl-2 text-left font-normal">
                  <span className="flex items-center justify-between gap-2">
                    <Link to={`/banks/${connection.id}`} className="truncate font-medium hover:underline">
                      {connection.aspspName}
                    </Link>
                    {connection.status === 'Active' ? (
                      <Badge variant="secondary">{c.active}</Badge>
                    ) : (
                      <ConnectionStatusBadge connection={connection} />
                    )}
                  </span>
                </th>
              </tr>
              {own.map((account) => (
                <tr key={account.id} className="border-t">
                  <th
                    scope="row"
                    className={
                      account.isActive
                        ? 'py-1.5 pr-3 pl-5 text-left font-normal'
                        : 'py-1.5 pr-3 pl-5 text-left font-normal text-muted-foreground'
                    }
                  >
                    {accountLabel(account)}
                    {account.ibanMasked && (
                      <span className="ml-2 text-xs text-muted-foreground">{account.ibanMasked}</span>
                    )}
                    {!account.isActive && <span className="ml-2 text-xs">{t.accounts.inactive}</span>}
                  </th>
                  <td
                    className={cn(
                      'py-1.5 pr-2 text-right tabular-nums',
                      account.balance && amountTone(account.balance.amount)
                    )}
                  >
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
                  </td>
                </tr>
              ))}
            </tbody>
          );
        })}
      </table>
      <Link to="/accounts" className="inline-block text-sm underline underline-offset-4">
        {c.allAccounts}
      </Link>
    </div>
  );
}
