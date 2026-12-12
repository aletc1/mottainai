import { useEffect } from 'react';
import { Navigate, useSearchParams } from 'react-router';
import { ProviderList } from '@/components/auth/provider-list';
import { MfaRecommendation } from '@/components/auth/mfa-recommendation';
import { ErrorNotice } from '@/components/error-notice';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { useSession } from '@/hooks/data/session';

/** Only a path of this site is accepted as the place to return to (the server checks again). */
function safeReturnUrl(value: string | null): string {
  return value && value.startsWith('/') && !value.startsWith('//') && !value.includes('\\') ? value : '/';
}

/** A place the server answers (an authorization request, say), which the router would otherwise take for a missing page. */
function isServerRoute(url: string): boolean {
  return /^\/(oauth|auth|api|mcp|banking|\.well-known)(\/|\?|$)/.test(url);
}

export function LoginPage() {
  const [params] = useSearchParams();
  const { data: session } = useSession();
  const returnUrl = safeReturnUrl(params.get('returnUrl'));
  const error = params.get('error');

  const serverRoute = isServerRoute(returnUrl);
  useEffect(() => {
    if (session && serverRoute) window.location.assign(returnUrl);
  }, [session, serverRoute, returnUrl]);

  if (session) return serverRoute ? null : <Navigate to={returnUrl} replace />;

  return (
    <Card>
      <CardHeader>
        <CardTitle>Sign in</CardTitle>
        <CardDescription>Use the account you were invited with. There is no password to remember.</CardDescription>
      </CardHeader>
      <CardContent className="space-y-4">
        <ErrorNotice code={error} />
        <ProviderList returnUrl={returnUrl} />
        <p className="text-sm text-muted-foreground">
          Access is by invitation only. If you have none, ask the person who runs your family.
        </p>
        <MfaRecommendation />
      </CardContent>
    </Card>
  );
}
