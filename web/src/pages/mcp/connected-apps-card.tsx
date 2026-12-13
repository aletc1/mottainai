import { ErrorNotice } from '@/components/error-notice';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { useConnectedApps, useRevokeConnectedApp, type ConnectedApp } from '@/hooks/data/mcp';

const scopeLabels: Record<string, string> = {
  'finance.read': 'Reads your family’s finance data',
  'finance.write': 'Changes categories, tags and rules'
};

function formatDate(value: string) {
  return new Date(value).toLocaleString(undefined, { dateStyle: 'medium', timeStyle: 'short' });
}

function ConnectedAppRow({ app, onRevoke, pending }: { app: ConnectedApp; onRevoke: () => void; pending: boolean }) {
  const scopes = app.scopes.filter((s) => s in scopeLabels);
  return (
    <li className="flex flex-wrap items-center gap-3 px-3 py-2 text-sm">
      <div className="min-w-0 flex-1">
        <div className="flex flex-wrap items-center gap-2">
          <span className="font-medium">{app.clientName}</span>
          <Badge variant="secondary">Unverified</Badge>
        </div>
        <p className="text-xs text-muted-foreground">
          {app.clientHost ? `${app.clientHost} · ` : ''}
          connected {formatDate(app.connectedAt)}
          {app.lastUsedAt ? ` · last active ${formatDate(app.lastUsedAt)}` : ''}
        </p>
        <p className="text-xs text-muted-foreground">{scopes.map((s) => scopeLabels[s]).join(' · ')}</p>
      </div>
      <Button variant="outline" size="sm" disabled={pending} onClick={onRevoke}>
        Disconnect
      </Button>
    </li>
  );
}

/** Account → Connected apps: the applications (Claude, for instance) this person let into their family's data, each of which can be cut off at once. */
export function ConnectedAppsCard() {
  const { data: apps, error: loadError } = useConnectedApps();
  const revoke = useRevokeConnectedApp();

  // Nothing connected and nothing wrong: the card has nothing to say, so it stays out of the way.
  if (!loadError && (apps?.length ?? 0) === 0) return null;

  return (
    <Card>
      <CardHeader>
        <CardTitle>Connected apps</CardTitle>
        <CardDescription>
          Applications you connected to your family’s data. Disconnecting stops one at once; it would have to ask you
          again to come back.
        </CardDescription>
      </CardHeader>
      <CardContent className="space-y-3">
        <ErrorNotice code={null} error={loadError ?? revoke.error} />
        <ul className="divide-y rounded-lg border">
          {(apps ?? []).map((app) => (
            <ConnectedAppRow key={app.id} app={app} pending={revoke.isPending} onRevoke={() => revoke.mutate(app.id)} />
          ))}
        </ul>
      </CardContent>
    </Card>
  );
}
