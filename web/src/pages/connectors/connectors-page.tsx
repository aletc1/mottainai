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
import { useT } from '@/lib/i18n/use-t';

function DeleteConnector({ connector, onDone }: { connector: Connector; onDone: () => void }) {
  const t = useT().connectors.list;
  const remove = useDeleteConnector();
  const [deleteData, setDeleteData] = useState(false);

  return (
    <div className="space-y-3 rounded-lg border bg-muted/40 p-3">
      <p className="text-sm">{t.deleteNotice(connector.connectionCount)}</p>
      <div className="space-y-1 text-sm">
        <label className="flex items-center gap-2">
          <input
            type="radio"
            name={`data-${connector.id}`}
            checked={!deleteData}
            onChange={() => setDeleteData(false)}
          />
          {t.keepData}
        </label>
        <label className="flex items-center gap-2">
          <input type="radio" name={`data-${connector.id}`} checked={deleteData} onChange={() => setDeleteData(true)} />
          {t.deleteData}
        </label>
      </div>
      <ErrorNotice error={remove.error} />
      <div className="flex gap-2">
        <Button
          variant="destructive"
          disabled={remove.isPending}
          onClick={() => remove.mutate({ id: connector.id, deleteData }, { onSuccess: onDone })}
        >
          {t.deleteConnector}
        </Button>
        <Button variant="outline" onClick={onDone}>
          {t.cancel}
        </Button>
      </div>
    </div>
  );
}

function ConnectorCard({ connector }: { connector: Connector }) {
  const t = useT().connectors.list;
  const [deleting, setDeleting] = useState(false);
  const unfinished = connector.status === 'PendingKey' || connector.status === 'PendingValidation';

  return (
    <Card>
      <CardHeader>
        <CardTitle className="flex flex-wrap items-center gap-2">
          {connector.name}
          <Badge variant={connector.status === 'Active' ? 'default' : 'secondary'}>{t.status[connector.status]}</Badge>
        </CardTitle>
        <CardDescription>
          {t.ownerLine(connector.ownerName, connector.isMine, formatDate(connector.createdAt))}
        </CardDescription>
      </CardHeader>
      <CardContent className="space-y-3">
        <p className="text-sm">
          {t.usage(connector.accountsUsed, connector.accountCapacity, connector.connectionCount)}
        </p>
        <div className="flex flex-wrap gap-2">
          {unfinished && connector.isMine && (
            <Button asChild>
              <Link to={`/connectors/new?id=${connector.id}`}>{t.continueSetup}</Link>
            </Button>
          )}
          {connector.canDelete && !deleting && (
            <Button variant="outline" onClick={() => setDeleting(true)}>
              {t.delete}
            </Button>
          )}
        </div>
        {deleting && <DeleteConnector connector={connector} onDone={() => setDeleting(false)} />}
      </CardContent>
    </Card>
  );
}

export function ConnectorsPage() {
  const t = useT().connectors.list;
  const { data, isPending, error } = useConnectors();

  return (
    <div className="space-y-6">
      <div className="flex items-center justify-between gap-2">
        <h1 className="text-2xl font-semibold tracking-tight">{t.title}</h1>
        <Button asChild>
          <Link to="/connectors/new">
            <Plus />
            {t.newConnector}
          </Link>
        </Button>
      </div>
      <p className="text-sm text-muted-foreground">{t.intro}</p>
      <ErrorNotice error={error} />
      {isPending && <Skeleton className="h-32 w-full" />}
      {data?.length === 0 && <p className="text-sm text-muted-foreground">{t.empty}</p>}
      {data?.map((connector) => (
        <ConnectorCard key={connector.id} connector={connector} />
      ))}
    </div>
  );
}
