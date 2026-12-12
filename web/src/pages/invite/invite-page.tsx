import { Navigate, useLocation } from 'react-router';
import { ProviderButton } from '@/components/auth/provider-buttons';
import { ErrorNotice } from '@/components/error-notice';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { useInvitationPreview } from '@/hooks/data/invitations';
import { useSession } from '@/hooks/data/session';

/**
 * The page behind an invitation link, `/invite#<token>`. The secret is in the URL fragment, which the browser never sends to a server: it is read here and
 * posted to the API in a request body. After that the server remembers it for a few minutes, so the buttons below only start the provider sign-in.
 */
export function InvitePage() {
  const token = useLocation().hash.slice(1);
  const { data: session } = useSession();
  const preview = useInvitationPreview(token);

  if (session) return <Navigate to="/" replace />;

  return (
    <Card>
      <CardHeader>
        <CardTitle>You are invited</CardTitle>
        <CardDescription>
          Choose the account you want to use. You can add the other one later from your account page.
        </CardDescription>
      </CardHeader>
      <CardContent className="space-y-4">
        {token.length === 0 && <ErrorNotice code="invitation-invalid" error={new Error('no token')} />}
        {token.length > 0 && preview.isPending && <Skeleton className="h-20 w-full" />}
        {preview.isError && <ErrorNotice code="invitation-invalid" error={preview.error} />}

        {preview.data && (
          <>
            <Alert>
              <AlertDescription>
                You are joining <strong>{preview.data.familyName}</strong> as <strong>{preview.data.role}</strong>. The
                invitation is valid until {new Date(preview.data.expiresAt).toLocaleString()}.
              </AlertDescription>
            </Alert>
            <div className="space-y-3">
              <ProviderButton provider="google" />
              <ProviderButton provider="microsoft" />
            </div>
            <p className="text-sm text-muted-foreground">
              If you take longer than about 15 minutes, open the link again.
            </p>
          </>
        )}
      </CardContent>
    </Card>
  );
}
