import { Navigate, useLocation } from 'react-router';
import { ProviderList } from '@/components/auth/provider-list';
import { ErrorNotice } from '@/components/error-notice';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { useInvitationPreview } from '@/hooks/data/invitations';
import { useSession } from '@/hooks/data/session';
import { formatDateTime } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';

/**
 * The page behind an invitation link, `/invite#<token>`. The secret is in the URL fragment, which the browser never sends to a server: it is read here and
 * posted to the API in a request body. After that the server remembers it for a few minutes, so the buttons below only start the provider sign-in.
 */
export function InvitePage() {
  const t = useT();
  const i = t.auth.invite;
  const token = useLocation().hash.slice(1);
  const { data: session } = useSession();
  const preview = useInvitationPreview(token);

  if (session) return <Navigate to="/" replace />;

  return (
    <Card>
      <CardHeader>
        <CardTitle>{i.title}</CardTitle>
        <CardDescription>{i.description}</CardDescription>
      </CardHeader>
      <CardContent className="space-y-4">
        {token.length === 0 && <ErrorNotice code="invitation-invalid" error={new Error('no token')} />}
        {token.length > 0 && preview.isPending && <Skeleton className="h-20 w-full" />}
        {preview.isError && <ErrorNotice code="invitation-invalid" error={preview.error} />}

        {preview.data && (
          <>
            <Alert>
              <AlertDescription>
                {i.joiningBefore}
                <strong>{preview.data.familyName}</strong>
                {i.joiningAs}
                <strong>{t.auth.roles[preview.data.role]}</strong>
                {i.validUntil(formatDateTime(preview.data.expiresAt))}
              </AlertDescription>
            </Alert>
            <ProviderList />
            <p className="text-sm text-muted-foreground">{i.reopen}</p>
          </>
        )}
      </CardContent>
    </Card>
  );
}
