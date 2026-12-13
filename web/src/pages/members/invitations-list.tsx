import { ErrorNotice } from '@/components/error-notice';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { useInvitations, useRevokeInvitation, type Invitation } from '@/hooks/data/invitations';
import { formatDateTime } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';

const stateVariant: Record<Invitation['state'], 'default' | 'secondary' | 'destructive'> = {
  Pending: 'default',
  Accepted: 'secondary',
  Revoked: 'destructive',
  Expired: 'secondary'
};

export function InvitationsList() {
  const t = useT();
  const i = t.members.invitations;
  const invitations = useInvitations();
  const revoke = useRevokeInvitation();

  if (!invitations.data?.length) return null;

  return (
    <Card>
      <CardHeader>
        <CardTitle>{i.title}</CardTitle>
        <CardDescription>{i.description}</CardDescription>
      </CardHeader>
      <CardContent className="space-y-3">
        <ErrorNotice error={invitations.error ?? revoke.error} />
        <ul className="divide-y rounded-lg border">
          {invitations.data.map((invitation) => (
            <li key={invitation.id} className="flex flex-wrap items-center gap-3 px-3 py-2 text-sm">
              <div className="min-w-0 flex-1">
                <p className="truncate font-medium">
                  {t.members.roles[invitation.role]}
                  {invitation.emailHint ? ` · ${invitation.emailHint}` : ''}
                </p>
                <p className="text-xs text-muted-foreground">
                  {i.dates(formatDateTime(invitation.createdAt), formatDateTime(invitation.expiresAt))}
                </p>
              </div>
              <Badge variant={stateVariant[invitation.state]}>{i.states[invitation.state]}</Badge>
              {invitation.state === 'Pending' && (
                <Button
                  variant="outline"
                  size="sm"
                  disabled={revoke.isPending}
                  onClick={() => revoke.mutate(invitation.id)}
                >
                  {i.revoke}
                </Button>
              )}
            </li>
          ))}
        </ul>
      </CardContent>
    </Card>
  );
}
