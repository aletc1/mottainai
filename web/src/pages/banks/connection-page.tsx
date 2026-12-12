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

function accountName(account: ConnectionAccount) {
  return account.displayName ?? account.name ?? account.ibanMasked ?? 'Account';
}

function RunTable({ run }: { run: SyncRunDetail }) {
  return (
    <div className="space-y-2">
      <p className="text-sm">
        <Badge variant={run.status === 'Succeeded' ? 'default' : run.status === 'Failed' ? 'destructive' : 'secondary'}>
          {run.status}
        </Badge>{' '}
        {run.trigger} · started {formatAgo(run.startedAt)}
        {run.finishedAt ? ` · finished ${formatDateTime(run.finishedAt)}` : ''}
      </p>
      <div className="overflow-x-auto">
        <table className="w-full text-sm">
          <thead>
            <tr className="border-b text-left text-muted-foreground">
              <th className="py-1 pr-3 font-medium">Account</th>
              <th className="py-1 pr-3 font-medium">Status</th>
              <th className="py-1 pr-3 text-right font-medium">New</th>
              <th className="py-1 pr-3 text-right font-medium">Updated</th>
              <th className="py-1 pr-3 text-right font-medium">Skipped</th>
              <th className="py-1 pr-3 text-right font-medium">Reconciled</th>
              <th className="py-1 pr-3 text-right font-medium">Cancelled</th>
              <th className="py-1 pr-3 text-right font-medium">Missing</th>
              <th className="py-1 pr-3 font-medium">History</th>
            </tr>
          </thead>
          <tbody>
            {run.accounts.map((a) => (
              <tr key={a.accountId} className="border-b last:border-0">
                <td className="py-1 pr-3">{a.accountName}</td>
                <td className="py-1 pr-3">{a.errorCode ? `${a.status} (${a.errorCode})` : a.status}</td>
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
        {connection.ownerName ?? 'A member'} · via {connection.connectorName}
        {connection.validUntil ? ` · consent until ${formatDate(connection.validUntil)}` : ''}
      </p>
      <p className="text-sm">{importLine(connection)}</p>
      <ConnectionActions connection={connection} onRevoked={() => void navigate('/banks')} />

      <Card>
        <CardHeader>
          <CardTitle>Accounts</CardTitle>
          <CardDescription>
            Name them and say who holds each one. An inactive account is not imported or counted.
          </CardDescription>
        </CardHeader>
        <CardContent className="space-y-4">
          {accounts.length === 0 && <p className="text-sm text-muted-foreground">The bank has shared no accounts.</p>}
          {accounts.map((account) => (
            <div key={account.id} className="space-y-3 border-b pb-4 last:border-0 last:pb-0">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <p className="font-medium">
                  {accountName(account)}{' '}
                  <span className="text-sm font-normal text-muted-foreground">
                    {account.ibanMasked ?? ''} · {account.currency} · {account.kind}
                  </span>
                </p>
                {account.importedHere && (
                  <Button
                    size="sm"
                    variant="outline"
                    onClick={() => setEditing(editing === account.id ? null : account.id)}
                  >
                    Edit
                  </Button>
                )}
              </div>
              {!account.importedHere && (
                <Alert>
                  <AlertDescription>
                    This account is already imported through{' '}
                    <Link to={`/banks/${account.importedThroughConnectionId}`} className="underline">
                      {account.importedThroughOwnerName ?? 'another member'}’s connection
                    </Link>
                    , so it is not imported again and nothing is counted twice.
                  </AlertDescription>
                </Alert>
              )}
              {editing === account.id && <AccountEditor account={account} onDone={() => setEditing(null)} />}
            </div>
          ))}
          <Button variant="ghost" size="sm" asChild>
            <Link to="/accounts">All accounts</Link>
          </Button>
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>Imports</CardTitle>
          <CardDescription>The first import brings the whole history the bank gives.</CardDescription>
        </CardHeader>
        <CardContent className="space-y-6">
          {runs.length === 0 && <p className="text-sm text-muted-foreground">No import yet.</p>}
          {runs.slice(0, 3).map((run) => (
            <RunTable key={run.id} run={run} />
          ))}
        </CardContent>
      </Card>
    </div>
  );
}
