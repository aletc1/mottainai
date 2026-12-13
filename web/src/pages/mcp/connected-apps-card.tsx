import { ErrorNotice } from '@/components/error-notice';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { useConnectedApps, useRevokeConnectedApp, type ConnectedApp } from '@/hooks/data/mcp';
import { formatDateTime } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';

function ConnectedAppRow({ app, onRevoke, pending }: { app: ConnectedApp; onRevoke: () => void; pending: boolean }) {
  const t = useT();
  const scopeLabels: Record<string, string> = t.mcp.scopeLabels;
  const scopes = app.scopes.filter((s) => s in scopeLabels);
  return (
    <li className="flex flex-wrap items-center gap-3 px-3 py-2 text-sm">
      <div className="min-w-0 flex-1">
        <div className="flex flex-wrap items-center gap-2">
          <span className="font-medium">{app.clientName}</span>
          <Badge variant="secondary">{t.mcp.connectedApps.unverified}</Badge>
        </div>
        <p className="text-xs text-muted-foreground">
          {t.mcp.connectedApps.meta(
            app.clientHost,
            formatDateTime(app.connectedAt),
            app.lastUsedAt ? formatDateTime(app.lastUsedAt) : null
          )}
        </p>
        <p className="text-xs text-muted-foreground">{scopes.map((s) => scopeLabels[s]).join(' · ')}</p>
      </div>
      <Button variant="outline" size="sm" disabled={pending} onClick={onRevoke}>
        {t.mcp.connectedApps.disconnect}
      </Button>
    </li>
  );
}

/** Account → Connected apps: the applications (Claude, for instance) this person let into their family's data, each of which can be cut off at once. */
export function ConnectedAppsCard() {
  const t = useT();
  const { data: apps, error: loadError } = useConnectedApps();
  const revoke = useRevokeConnectedApp();

  // Nothing connected and nothing wrong: the card has nothing to say, so it stays out of the way.
  if (!loadError && (apps?.length ?? 0) === 0) return null;

  return (
    <Card>
      <CardHeader>
        <CardTitle>{t.mcp.connectedApps.title}</CardTitle>
        <CardDescription>{t.mcp.connectedApps.description}</CardDescription>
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
