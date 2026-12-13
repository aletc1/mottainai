import { useState } from 'react';
import { useSearchParams } from 'react-router';
import { ShieldAlert } from 'lucide-react';
import { ErrorNotice } from '@/components/error-notice';
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardFooter, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { useT } from '@/lib/i18n/use-t';
import { isLocalAuthorizeUrl, useApproveConsent, useConsentContext, useDenyConsent } from '@/hooks/data/mcp';

/**
 * The consent screen for a connection from an MCP client such as Claude (ADR 0015). It leads with what can be trusted (the host that publishes the client's identity,
 * or where the person will be sent back to) and says plainly that the name is the client's own claim. Nothing here is a bank credential: the connection can read
 * and classify, never connect banks, move money or delete data.
 */
export function ConsentPage() {
  const t = useT();
  const c = t.mcp.consent;
  const scopeText: Record<string, { title: string; detail: string }> = c.scopes;
  const [params] = useSearchParams();
  const requested = params.get('request');
  const request = requested !== null && isLocalAuthorizeUrl(requested) ? requested : null;
  const context = useConsentContext(request);
  const approve = useApproveConsent();
  const deny = useDenyConsent();
  // Every optional scope starts ticked; the person unticks what they do not want to give.
  const [unticked, setUnticked] = useState<readonly string[]>([]);
  const busy = approve.isPending || deny.isPending || approve.isSuccess || deny.isSuccess;

  if (request === null) return <ErrorNotice code="invalid-request" />;
  if (context.isPending) return <Skeleton className="h-64 w-full" />;
  if (context.isError) return <ErrorNotice error={context.error} />;

  const { client, family, scopes, staysConnected } = context.data;
  const asker = client.identifiedBy ?? client.redirectHost;
  const isTicked = (name: string) => !unticked.includes(name);
  // Saving an analysis is meaningless without reading the market, so it cannot stay ticked on its own (the server drops it too).
  const effective = (name: string) =>
    isTicked(name) &&
    (name !== 'investment.write' || (isTicked('market.read') && scopes.some((s) => s.name === 'market.read')));
  const toggle = (name: string, on: boolean) =>
    setUnticked((current) => (on ? current.filter((n) => n !== name) : [...current.filter((n) => n !== name), name]));
  const granted = scopes.filter((scope) => scope.required || effective(scope.name)).map((scope) => scope.name);

  return (
    <Card>
      <CardHeader>
        <CardTitle>{c.connect(asker)}</CardTitle>
        <CardDescription>
          {c.actsForBefore}
          <strong>{family.name}</strong>
          {c.actsForAfter}
        </CardDescription>
      </CardHeader>
      <CardContent className="space-y-4">
        <Alert variant="destructive">
          <ShieldAlert />
          <AlertTitle>{c.unverifiedTitle}</AlertTitle>
          <AlertDescription>
            {c.callsItself(client.name)}{' '}
            {client.identifiedBy ? (
              <>
                {c.identifiedByBefore}
                <strong>{client.identifiedBy}</strong>
                {c.identifiedByAfter}
              </>
            ) : (
              <>
                {c.registeredBefore}
                <strong>{asker}</strong>
                {c.registeredAfter}
              </>
            )}{' '}
            {c.sentBackBefore}
            <strong>{client.redirectHost}</strong>
            {c.sentBackAfter}
          </AlertDescription>
        </Alert>

        <ul className="space-y-3">
          {scopes.map((scope) => {
            const text = scopeText[scope.name];
            const checked = scope.required || effective(scope.name);
            const dependsOnMarket = scope.name === 'investment.write' && !isTicked('market.read');
            return (
              <li key={scope.name} className="flex items-start gap-3 text-sm">
                <input
                  id={`scope-${scope.name}`}
                  type="checkbox"
                  className="mt-1 size-4 accent-primary"
                  checked={checked}
                  disabled={scope.required || busy || dependsOnMarket}
                  onChange={(event) => toggle(scope.name, event.target.checked)}
                />
                <label htmlFor={`scope-${scope.name}`} className="space-y-0.5">
                  <span className="block font-medium">{text?.title ?? scope.name}</span>
                  <span className="block text-muted-foreground">{text?.detail}</span>
                </label>
              </li>
            );
          })}
        </ul>

        {staysConnected && <p className="text-xs text-muted-foreground">{c.staysConnected}</p>}
        <ErrorNotice error={approve.error ?? deny.error} />
      </CardContent>
      <CardFooter className="justify-end gap-2">
        <Button variant="outline" disabled={busy} onClick={() => deny.mutate(request)}>
          {c.cancel}
        </Button>
        <Button
          disabled={busy}
          onClick={() =>
            approve.mutate({
              request,
              scopes: granted
            })
          }
        >
          {c.allow}
        </Button>
      </CardFooter>
    </Card>
  );
}
