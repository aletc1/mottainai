import { Plus } from 'lucide-react';
import { useState } from 'react';
import { Link } from 'react-router';
import { ErrorNotice } from '@/components/error-notice';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { useConnectors, useDeleteConnector, type Connector } from '@/hooks/data/connectors';
import { formatDate } from '@/lib/format';

const statusLabel: Record<Connector['status'], string> = {
  PendingKey: 'Key pending',
  PendingValidation: 'Pending validation',
  Active: 'Active',
  Deleted: 'Deleted'
};

function DeleteConnector({ connector, onDone }: { connector: Connector; onDone: () => void }) {
  const remove = useDeleteConnector();
  const [deleteData, setDeleteData] = useState(false);

  return (
    <div className="space-y-3 rounded-lg border bg-muted/40 p-3">
      <p className="text-sm">
        This revokes {connector.connectionCount} bank connection{connector.connectionCount === 1 ? '' : 's'} and deletes
        the connector key. It cannot be undone.
      </p>
      <div className="space-y-1 text-sm">
        <label className="flex items-center gap-2">
          <input
            type="radio"
            name={`data-${connector.id}`}
            checked={!deleteData}
            onChange={() => setDeleteData(false)}
          />
          Keep the imported data
        </label>
        <label className="flex items-center gap-2">
          <input type="radio" name={`data-${connector.id}`} checked={deleteData} onChange={() => setDeleteData(true)} />
          Delete the imported data too (accounts and movements)
        </label>
      </div>
      <ErrorNotice error={remove.error} />
      <div className="flex gap-2">
        <Button
          variant="destructive"
          disabled={remove.isPending}
          onClick={() => remove.mutate({ id: connector.id, deleteData }, { onSuccess: onDone })}
        >
          Delete connector
        </Button>
        <Button variant="outline" onClick={onDone}>
          Cancel
        </Button>
      </div>
    </div>
  );
}

function ConnectorCard({ connector }: { connector: Connector }) {
  const [deleting, setDeleting] = useState(false);
  const unfinished = connector.status === 'PendingKey' || connector.status === 'PendingValidation';

  return (
    <Card>
      <CardHeader>
        <CardTitle className="flex flex-wrap items-center gap-2">
          {connector.name}
          <Badge variant={connector.status === 'Active' ? 'default' : 'secondary'}>
            {statusLabel[connector.status]}
          </Badge>
        </CardTitle>
        <CardDescription>
          Owner {connector.ownerName ?? 'unknown'}
          {connector.isMine ? ' (you)' : ''} · created {formatDate(connector.createdAt)}
        </CardDescription>
      </CardHeader>
      <CardContent className="space-y-3">
        <p className="text-sm">
          {connector.accountsUsed} / {connector.accountCapacity} accounts · {connector.connectionCount} bank connection
          {connector.connectionCount === 1 ? '' : 's'}
        </p>
        <div className="flex flex-wrap gap-2">
          {unfinished && connector.isMine && (
            <Button asChild>
              <Link to={`/connectors/new?id=${connector.id}`}>Continue setup</Link>
            </Button>
          )}
          {connector.canDelete && !deleting && (
            <Button variant="outline" onClick={() => setDeleting(true)}>
              Delete
            </Button>
          )}
        </div>
        {deleting && <DeleteConnector connector={connector} onDone={() => setDeleting(false)} />}
      </CardContent>
    </Card>
  );
}

export function ConnectorsPage() {
  const { data, isPending, error } = useConnectors();

  return (
    <div className="space-y-6">
      <div className="flex items-center justify-between gap-2">
        <h1 className="text-2xl font-semibold tracking-tight">Connectors</h1>
        <Button asChild>
          <Link to="/connectors/new">
            <Plus />
            New connector
          </Link>
        </Button>
      </div>
      <p className="text-sm text-muted-foreground">
        A connector is your own Enable Banking application: the key that proves to the banks it is you stays in our key
        vault and never leaves it. Everyone in the family sees all connectors; you connect banks only through your own.
      </p>
      <ErrorNotice error={error} />
      {isPending && <Skeleton className="h-32 w-full" />}
      {data?.length === 0 && <p className="text-sm text-muted-foreground">There are no connectors yet.</p>}
      {data?.map((connector) => (
        <ConnectorCard key={connector.id} connector={connector} />
      ))}
    </div>
  );
}
