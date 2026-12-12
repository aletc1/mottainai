import { ErrorNotice } from '@/components/error-notice';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { useInvitations, useRevokeInvitation, type Invitation } from '@/hooks/data/invitations';

const stateVariant: Record<Invitation['state'], 'default' | 'secondary' | 'destructive'> = {
  Pending: 'default',
  Accepted: 'secondary',
  Revoked: 'destructive',
  Expired: 'secondary'
};

export function InvitationsList() {
  const invitations = useInvitations();
  const revoke = useRevokeInvitation();

  if (!invitations.data?.length) return null;

  return (
    <Card>
      <CardHeader>
        <CardTitle>Invitations</CardTitle>
        <CardDescription>
          The links themselves are not kept anywhere, so they cannot be shown again. Revoke one to make it stop working.
        </CardDescription>
      </CardHeader>
      <CardContent className="space-y-3">
        <ErrorNotice error={invitations.error ?? revoke.error} />
        <ul className="divide-y rounded-lg border">
          {invitations.data.map((invitation) => (
            <li key={invitation.id} className="flex flex-wrap items-center gap-3 px-3 py-2 text-sm">
              <div className="min-w-0 flex-1">
                <p className="truncate font-medium">
                  {invitation.role}
                  {invitation.emailHint ? ` · ${invitation.emailHint}` : ''}
                </p>
                <p className="text-xs text-muted-foreground">
                  Created {new Date(invitation.createdAt).toLocaleString()} · valid until{' '}
                  {new Date(invitation.expiresAt).toLocaleString()}
                </p>
              </div>
              <Badge variant={stateVariant[invitation.state]}>{invitation.state}</Badge>
              {invitation.state === 'Pending' && (
                <Button
                  variant="outline"
                  size="sm"
                  disabled={revoke.isPending}
                  onClick={() => revoke.mutate(invitation.id)}
                >
                  Revoke
                </Button>
              )}
            </li>
          ))}
        </ul>
      </CardContent>
    </Card>
  );
}
