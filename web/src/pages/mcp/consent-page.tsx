import { useState } from 'react';
import { useSearchParams } from 'react-router';
import { ShieldAlert } from 'lucide-react';
import { ErrorNotice } from '@/components/error-notice';
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardFooter, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { isLocalAuthorizeUrl, useApproveConsent, useConsentContext, useDenyConsent } from '@/hooks/data/mcp';

const scopeText: Record<string, { title: string; detail: string }> = {
  'finance.read': {
    title: 'Read your family’s finance data',
    detail: 'Transactions, accounts, categories, tags, rules and totals.'
  },
  'finance.write': {
    title: 'Change how it is classified',
    detail:
      'Create categories, tags and rules and reclassify movements. Every change is a draft you can review first, and can be undone.'
  }
};

/**
 * The consent screen for a connection from an MCP client such as Claude (ADR 0015). It leads with what can be trusted (the host that publishes the client's identity,
 * or where the person will be sent back to) and says plainly that the name is the client's own claim. Nothing here is a bank credential: the connection can read
 * and classify, never connect banks, move money or delete data.
 */
export function ConsentPage() {
  const [params] = useSearchParams();
  const requested = params.get('request');
  const request = requested !== null && isLocalAuthorizeUrl(requested) ? requested : null;
  const context = useConsentContext(request);
  const approve = useApproveConsent();
  const deny = useDenyConsent();
  const [write, setWrite] = useState(true);
  const busy = approve.isPending || deny.isPending || approve.isSuccess || deny.isSuccess;

  if (request === null) return <ErrorNotice code="invalid-request" />;
  if (context.isPending) return <Skeleton className="h-64 w-full" />;
  if (context.isError) return <ErrorNotice error={context.error} />;

  const { client, family, scopes, staysConnected } = context.data;
  const asker = client.identifiedBy ?? client.redirectHost;
  const offersWrite = scopes.some((scope) => scope.name === 'finance.write');

  return (
    <Card>
      <CardHeader>
        <CardTitle>Connect {asker}?</CardTitle>
        <CardDescription>
          It will act for <strong>{family.name}</strong>, with your access.
        </CardDescription>
      </CardHeader>
      <CardContent className="space-y-4">
        <Alert variant="destructive">
          <ShieldAlert />
          <AlertTitle>Unverified application</AlertTitle>
          <AlertDescription>
            It calls itself “{client.name}”, but Mottainai cannot check that.{' '}
            {client.identifiedBy ? (
              <>
                It is identified by <strong>{client.identifiedBy}</strong>.
              </>
            ) : (
              <>
                It registered itself automatically. Only continue if you started this from <strong>{asker}</strong>.
              </>
            )}{' '}
            You will be sent back to <strong>{client.redirectHost}</strong>.
          </AlertDescription>
        </Alert>

        <ul className="space-y-3">
          {scopes.map((scope) => {
            const text = scopeText[scope.name];
            const checked = scope.required || write;
            return (
              <li key={scope.name} className="flex items-start gap-3 text-sm">
                <input
                  id={`scope-${scope.name}`}
                  type="checkbox"
                  className="mt-1 size-4 accent-primary"
                  checked={checked}
                  disabled={scope.required || busy}
                  onChange={(event) => setWrite(event.target.checked)}
                />
                <label htmlFor={`scope-${scope.name}`} className="space-y-0.5">
                  <span className="block font-medium">{text?.title ?? scope.name}</span>
                  <span className="block text-muted-foreground">{text?.detail}</span>
                </label>
              </li>
            );
          })}
        </ul>

        {staysConnected && (
          <p className="text-xs text-muted-foreground">
            It stays connected until you remove it under Account → Connected apps, or for 14 days without use.
          </p>
        )}
        <ErrorNotice error={approve.error ?? deny.error} />
      </CardContent>
      <CardFooter className="justify-end gap-2">
        <Button variant="outline" disabled={busy} onClick={() => deny.mutate(request)}>
          Cancel
        </Button>
        <Button
          disabled={busy}
          onClick={() =>
            approve.mutate({
              request,
              scopes: ['finance.read', ...(offersWrite && write ? ['finance.write'] : [])]
            })
          }
        >
          Allow
        </Button>
      </CardFooter>
    </Card>
  );
}
