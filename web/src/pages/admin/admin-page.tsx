import { useState } from 'react';
import { CopyLink } from '@/components/copy-link';
import { ErrorNotice } from '@/components/error-notice';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Skeleton } from '@/components/ui/skeleton';
import { useAdminTenants, useCreateFamily, useRevokeOwnerInvitation, type CreatedFamily } from '@/hooks/data/admin';
import { useSession } from '@/hooks/data/session';
import { MarketAdmin } from '@/pages/admin/market-admin';

/** Platform administration: families and their first Owner. It shows counts only; a family's data is never reachable from here. */
export function AdminPage() {
  const { data: session } = useSession();
  const tenants = useAdminTenants();
  const create = useCreateFamily();
  const revoke = useRevokeOwnerInvitation();
  const [name, setName] = useState('');
  const [owner, setOwner] = useState<'Me' | 'Invite'>('Invite');
  const [created, setCreated] = useState<CreatedFamily | null>(null);
  const canBeOwner = !session?.tenant;

  return (
    <div className="space-y-6">
      <h1 className="text-2xl font-semibold tracking-tight">Administration</h1>

      <Card>
        <CardHeader>
          <CardTitle>Create a family</CardTitle>
          <CardDescription>
            A family is one tenant: everyone in it sees the same data. Make yourself its Owner, or create it and invite
            the person who will own it.
          </CardDescription>
        </CardHeader>
        <CardContent className="space-y-4">
          <form
            className="space-y-3"
            onSubmit={(event) => {
              event.preventDefault();
              create.mutate(
                { name: name.trim(), owner: canBeOwner ? owner : 'Invite' },
                {
                  onSuccess: (family) => {
                    setCreated(family);
                    setName('');
                  }
                }
              );
            }}
          >
            <div className="space-y-1.5">
              <Label htmlFor="family-name">Family name</Label>
              <Input
                id="family-name"
                value={name}
                onChange={(event) => setName(event.target.value)}
                maxLength={200}
                required
              />
            </div>
            <fieldset className="space-y-1.5">
              <legend className="text-sm font-medium">Owner</legend>
              <label className="flex items-center gap-2 text-sm">
                <input type="radio" name="owner" checked={owner === 'Invite'} onChange={() => setOwner('Invite')} />
                Invite someone as Owner
              </label>
              <label className="flex items-center gap-2 text-sm">
                <input
                  type="radio"
                  name="owner"
                  checked={canBeOwner && owner === 'Me'}
                  disabled={!canBeOwner}
                  onChange={() => setOwner('Me')}
                />
                Me{!canBeOwner ? ' (you already belong to a family)' : ''}
              </label>
            </fieldset>
            <Button type="submit" disabled={create.isPending || name.trim().length === 0}>
              Create family
            </Button>
          </form>
          <ErrorNotice error={create.error ?? revoke.error} />

          {created && (
            <div className="space-y-3">
              <Alert>
                <AlertDescription>
                  <strong>{created.name}</strong> was created
                  {created.ownerInvitation ? '. Send the link below to its future Owner.' : ' and you are its Owner.'}
                </AlertDescription>
              </Alert>
              {created.ownerInvitation && (
                <>
                  <CopyLink link={created.ownerInvitation.link} expiresAt={created.ownerInvitation.expiresAt} />
                  <Button
                    variant="outline"
                    size="sm"
                    disabled={revoke.isPending}
                    onClick={() =>
                      revoke.mutate(
                        { tenantId: created.tenantId, invitationId: created.ownerInvitation!.id },
                        { onSuccess: () => setCreated(null) }
                      )
                    }
                  >
                    Revoke this invitation
                  </Button>
                </>
              )}
            </div>
          )}
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>Families</CardTitle>
          <CardDescription>Names and counts only.</CardDescription>
        </CardHeader>
        <CardContent>
          {tenants.isPending && <Skeleton className="h-20 w-full" />}
          <ErrorNotice error={tenants.error} />
          {tenants.data?.length === 0 && <p className="text-sm text-muted-foreground">No families yet.</p>}
          <ul className="divide-y rounded-lg border empty:hidden">
            {tenants.data?.map((tenant) => (
              <li key={tenant.id} className="flex flex-wrap items-center gap-3 px-3 py-2 text-sm">
                <span className="flex-1 font-medium">{tenant.name}</span>
                <span className="text-xs text-muted-foreground">
                  created {new Date(tenant.createdAt).toLocaleDateString()}
                </span>
                <Badge variant="secondary">{tenant.memberCount} members</Badge>
                {tenant.pendingInvitations > 0 && <Badge>{tenant.pendingInvitations} pending</Badge>}
              </li>
            ))}
          </ul>
        </CardContent>
      </Card>

      <MarketAdmin />
    </div>
  );
}
