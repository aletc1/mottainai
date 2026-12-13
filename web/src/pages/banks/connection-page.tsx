import { useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router';
import { ErrorNotice } from '@/components/error-notice';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { useBankConnection, type ConnectionAccount, type SyncRunDetail } from '@/hooks/data/banks';
import { formatAgo, formatDate, formatDateTime } from '@/lib/format';
import { AccountEditor } from '@/pages/accounts/account-editor';
import { ConnectionActions } from '@/pages/banks/connection-actions';
import { ConnectionStatusBadge } from '@/pages/banks/connection-status';
import { importLine } from '@/pages/banks/import-line';
import { useT } from '@/lib/i18n/use-t';

function accountName(account: ConnectionAccount, fallback: string) {
  return account.displayName ?? account.name ?? account.ibanMasked ?? fallback;
}

function RunTable({ run }: { run: SyncRunDetail }) {
  const t = useT().banks.connection;
  return (
    <div className="space-y-2">
      <p className="text-sm">
        <Badge variant={run.status === 'Succeeded' ? 'default' : run.status === 'Failed' ? 'destructive' : 'secondary'}>
          {t.runStatus[run.status] ?? run.status}
        </Badge>{' '}
        {t.trigger[run.trigger] ?? run.trigger} · {t.startedAgo(formatAgo(run.startedAt))}
        {run.finishedAt ? ` · ${t.finishedAt(formatDateTime(run.finishedAt))}` : ''}
      </p>
      <div className="overflow-x-auto">
        <table className="w-full text-sm">
          <thead>
            <tr className="border-b text-left text-muted-foreground">
              <th className="py-1 pr-3 font-medium">{t.columns.account}</th>
              <th className="py-1 pr-3 font-medium">{t.columns.status}</th>
              <th className="py-1 pr-3 text-right font-medium">{t.columns.new}</th>
              <th className="py-1 pr-3 text-right font-medium">{t.columns.updated}</th>
              <th className="py-1 pr-3 text-right font-medium">{t.columns.skipped}</th>
              <th className="py-1 pr-3 text-right font-medium">{t.columns.reconciled}</th>
              <th className="py-1 pr-3 text-right font-medium">{t.columns.cancelled}</th>
              <th className="py-1 pr-3 text-right font-medium">{t.columns.missing}</th>
              <th className="py-1 pr-3 font-medium">{t.columns.history}</th>
            </tr>
          </thead>
          <tbody>
            {run.accounts.map((a) => (
              <tr key={a.accountId} className="border-b last:border-0">
                <td className="py-1 pr-3">{a.accountName}</td>
                <td className="py-1 pr-3">
                  {a.errorCode
                    ? `${t.runStatus[a.status] ?? a.status} (${a.errorCode})`
                    : (t.runStatus[a.status] ?? a.status)}
                </td>
                <td className="py-1 pr-3 text-right">{a.txNew}</td>
                <td className="py-1 pr-3 text-right">{a.txUpdated}</td>
                <td className="py-1 pr-3 text-right">{a.txSkipped}</td>
                <td className="py-1 pr-3 text-right">{a.txReconciled}</td>
                <td className="py-1 pr-3 text-right">{a.txCancelled}</td>
                <td className="py-1 pr-3 text-right">{a.txMissing}</td>
                <td className="py-1 pr-3">
                  {a.oldestBookingDate
                    ? `${formatDate(a.oldestBookingDate)} → ${formatDate(a.newestBookingDate)}${a.strategy ? ` (${a.strategy})` : ''}`
                    : (a.strategy ?? '')}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}

/** Where the bank redirect lands: the connection, its accounts to name and assign, and the import as it runs (the page refreshes itself while it does). */
export function ConnectionPage() {
  const { id = '' } = useParams();
  const all = useT();
  const t = all.banks.connection;
  const tList = all.banks.list;
  const navigate = useNavigate();
  const { data, isPending, error } = useBankConnection(id);
  const [editing, setEditing] = useState<string | null>(null);

  if (isPending) return <Skeleton className="h-40 w-full" />;
  if (error || !data) return <ErrorNotice error={error ?? new Error('not found')} code="connection-not-found" />;

  const { connection, accounts, runs } = data;

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center gap-2">
        <h1 className="text-2xl font-semibold tracking-tight">{connection.aspspName}</h1>
        <ConnectionStatusBadge connection={connection} />
      </div>
      <p className="text-sm text-muted-foreground">
        {t.via(connection.ownerName, connection.connectorName)}
        {connection.validUntil ? ` · ${tList.consentUntil(formatDate(connection.validUntil))}` : ''}
      </p>
      <p className="text-sm">{importLine(connection, all)}</p>
      <ConnectionActions connection={connection} onRevoked={() => void navigate('/banks')} />

      <Card>
        <CardHeader>
          <CardTitle>{t.accountsTitle}</CardTitle>
          <CardDescription>{t.accountsDescription}</CardDescription>
        </CardHeader>
        <CardContent className="space-y-4">
          {accounts.length === 0 && <p className="text-sm text-muted-foreground">{t.noAccounts}</p>}
          {accounts.map((account) => (
            <div key={account.id} className="space-y-3 border-b pb-4 last:border-0 last:pb-0">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <p className="font-medium">
                  {accountName(account, t.accountFallback)}{' '}
                  <span className="text-sm font-normal text-muted-foreground">
                    {account.ibanMasked ?? ''} · {account.currency} · {t.kind[account.kind] ?? account.kind}
                  </span>
                </p>
                {account.importedHere && (
                  <Button
                    size="sm"
                    variant="outline"
                    onClick={() => setEditing(editing === account.id ? null : account.id)}
                  >
                    {t.edit}
                  </Button>
                )}
              </div>
              {!account.importedHere && (
                <Alert>
                  <AlertDescription>
                    {t.importedThroughBefore}{' '}
                    <Link to={`/banks/${account.importedThroughConnectionId}`} className="underline">
                      {t.importedThroughLink(account.importedThroughOwnerName)}
                    </Link>
                    {t.importedThroughAfter}
                  </AlertDescription>
                </Alert>
              )}
              {editing === account.id && <AccountEditor account={account} onDone={() => setEditing(null)} />}
            </div>
          ))}
          <Button variant="ghost" size="sm" asChild>
            <Link to="/accounts">{t.allAccounts}</Link>
          </Button>
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>{t.importsTitle}</CardTitle>
          <CardDescription>{t.importsDescription}</CardDescription>
        </CardHeader>
        <CardContent className="space-y-6">
          {runs.length === 0 && <p className="text-sm text-muted-foreground">{t.noImports}</p>}
          {runs.slice(0, 3).map((run) => (
            <RunTable key={run.id} run={run} />
          ))}
        </CardContent>
      </Card>
    </div>
  );
}
