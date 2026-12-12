import { Plus } from 'lucide-react';
import { Link, useSearchParams } from 'react-router';
import { ErrorNotice } from '@/components/error-notice';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { useBankConnections } from '@/hooks/data/banks';
import { ConnectionActions } from '@/pages/banks/connection-actions';
import { ConnectionStatusBadge } from '@/pages/banks/connection-status';
import { importLine } from '@/pages/banks/import-line';
import { formatDate } from '@/lib/format';

export function BanksPage() {
  const [params] = useSearchParams();
  // The callback answers `?error=state_invalid`: only our own technical codes travel in the address.
  const error = params.get('error')?.replaceAll('_', '-');
  const { data, isPending, error: loadError } = useBankConnections();

  return (
    <div className="space-y-6">
      <div className="flex items-center justify-between gap-2">
        <h1 className="text-2xl font-semibold tracking-tight">Bank connections</h1>
        <Button asChild>
          <Link to="/banks/connect">
            <Plus />
            Connect a bank
          </Link>
        </Button>
      </div>
      <ErrorNotice code={error} />
      <ErrorNotice error={loadError} />
      {isPending && <Skeleton className="h-32 w-full" />}
      {data?.length === 0 && <p className="text-sm text-muted-foreground">No bank is connected yet.</p>}
      {data?.map((connection) => (
        <Card key={connection.id}>
          <CardHeader>
            <CardTitle className="flex flex-wrap items-center gap-2">
              <Link to={`/banks/${connection.id}`} className="hover:underline">
                {connection.aspspName}
              </Link>
              <ConnectionStatusBadge connection={connection} />
            </CardTitle>
            <CardDescription>
              {connection.ownerName ?? 'A member'}
              {connection.isMine ? ' (you)' : ''} · via {connection.connectorName} · {connection.accountCount} account
              {connection.accountCount === 1 ? '' : 's'}
            </CardDescription>
          </CardHeader>
          <CardContent className="space-y-3">
            <p className="text-sm">
              {importLine(connection)}
              {connection.validUntil ? ` · consent until ${formatDate(connection.validUntil)}` : ''}
            </p>
            <ConnectionActions connection={connection} />
          </CardContent>
        </Card>
      ))}
    </div>
  );
}
