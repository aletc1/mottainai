import { Navigate, useSearchParams } from 'react-router';
import { ProviderButton } from '@/components/auth/provider-buttons';
import { MfaRecommendation } from '@/components/auth/mfa-recommendation';
import { ErrorNotice } from '@/components/error-notice';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { useSession } from '@/hooks/data/session';

/** Only a path of this site is accepted as the place to return to (the server checks again). */
function safeReturnUrl(value: string | null): string {
  return value && value.startsWith('/') && !value.startsWith('//') && !value.includes('\\') ? value : '/';
}

export function LoginPage() {
  const [params] = useSearchParams();
  const { data: session } = useSession();
  const returnUrl = safeReturnUrl(params.get('returnUrl'));
  const error = params.get('error');

  if (session) return <Navigate to={returnUrl} replace />;

  return (
    <Card>
      <CardHeader>
        <CardTitle>Sign in</CardTitle>
        <CardDescription>
          Use the Google or Microsoft account you were invited with. There is no password to remember.
        </CardDescription>
      </CardHeader>
      <CardContent className="space-y-4">
        <ErrorNotice code={error} />
        <div className="space-y-3">
          <ProviderButton provider="google" returnUrl={returnUrl} />
          <ProviderButton provider="microsoft" returnUrl={returnUrl} />
        </div>
        <p className="text-sm text-muted-foreground">
          Access is by invitation only. If you have none, ask the person who runs your family.
        </p>
        <MfaRecommendation />
      </CardContent>
    </Card>
  );
}
