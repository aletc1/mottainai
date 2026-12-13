import { useSearchParams } from 'react-router';
import { MfaRecommendation } from '@/components/auth/mfa-recommendation';
import { ErrorNotice } from '@/components/error-notice';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { ConnectedAppsCard } from '@/pages/mcp/connected-apps-card';
import { useLinkProvider, useUnlinkProvider } from '@/hooks/data/account';
import { useT } from '@/lib/i18n/use-t';
import { useAvailableProviders, useSession, useSignOutEverywhere, type Provider } from '@/hooks/data/session';

const names: Record<Provider, string> = { google: 'Google', microsoft: 'Microsoft' };

export function AccountPage() {
  const t = useT();
  const a = t.account;
  const { data: session } = useSession();
  const [params] = useSearchParams();
  const link = useLinkProvider();
  const unlink = useUnlinkProvider();
  const signOutEverywhere = useSignOutEverywhere();

  const available = useAvailableProviders().data ?? [];

  if (!session) return null;
  const linked = session.providers;
  // A provider that is not configured here cannot be linked, but one already linked stays visible so it can be unlinked.
  const all = (['google', 'microsoft'] as Provider[]).filter((p) => available.includes(p) || linked.includes(p));

  return (
    <div className="space-y-6">
      <h1 className="text-2xl font-semibold tracking-tight">{a.title}</h1>

      <Card>
        <CardHeader>
          <CardTitle>{session.user.displayName ?? a.you}</CardTitle>
          <CardDescription>
            {session.user.email ?? a.noEmail} ·{' '}
            {session.role ? a.roles[session.role] : session.platformAdmin ? a.platformAdmin : ''}
            {session.tenant ? a.ofFamily(session.tenant.name) : ''}
          </CardDescription>
        </CardHeader>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>{a.signIn.title}</CardTitle>
          <CardDescription>{a.signIn.description}</CardDescription>
        </CardHeader>
        <CardContent className="space-y-3">
          <ErrorNotice code={params.get('error')} error={link.error ?? unlink.error} />
          <ul className="divide-y rounded-lg border">
            {all.map((provider) => {
              const isLinked = linked.includes(provider);
              return (
                <li key={provider} className="flex items-center gap-3 px-3 py-2 text-sm">
                  <span className="flex-1 font-medium">{names[provider]}</span>
                  {isLinked ? (
                    <>
                      <Badge variant="secondary">{a.signIn.linked}</Badge>
                      <Button
                        variant="outline"
                        size="sm"
                        disabled={linked.length < 2 || unlink.isPending}
                        onClick={() => unlink.mutate(provider)}
                      >
                        {a.signIn.unlink}
                      </Button>
                    </>
                  ) : (
                    <Button size="sm" disabled={link.isPending} onClick={() => link.mutate(provider)}>
                      {a.signIn.link(names[provider])}
                    </Button>
                  )}
                </li>
              );
            })}
          </ul>
          {linked.length < 2 && <p className="text-xs text-muted-foreground">{a.signIn.onlyMethod}</p>}
        </CardContent>
      </Card>

      <MfaRecommendation />

      <ConnectedAppsCard />

      <Card>
        <CardHeader>
          <CardTitle>{a.devices.title}</CardTitle>
          <CardDescription>{a.devices.description}</CardDescription>
        </CardHeader>
        <CardContent>
          <Button
            variant="destructive"
            disabled={signOutEverywhere.isPending}
            onClick={() => signOutEverywhere.mutate()}
          >
            {a.devices.signOutAll}
          </Button>
        </CardContent>
      </Card>
    </div>
  );
}
