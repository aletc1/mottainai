import { useState } from 'react';
import { CopyLink } from '@/components/copy-link';
import { ErrorNotice } from '@/components/error-notice';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { useCreateInvitation, type CreatedInvitation } from '@/hooks/data/invitations';
import type { Role } from '@/hooks/data/session';

export function InviteForm() {
  const create = useCreateInvitation();
  const [role, setRole] = useState<Role>('Member');
  const [emailHint, setEmailHint] = useState('');
  const [created, setCreated] = useState<CreatedInvitation | null>(null);

  return (
    <Card>
      <CardHeader>
        <CardTitle>Invite someone</CardTitle>
        <CardDescription>
          They sign in with Google or Microsoft through a single-use link that is valid for 72 hours. The e-mail is only
          a reminder of who it is for.
        </CardDescription>
      </CardHeader>
      <CardContent className="space-y-4">
        <form
          className="grid gap-3 sm:grid-cols-[1fr_10rem_auto] sm:items-end"
          onSubmit={(event) => {
            event.preventDefault();
            create.mutate(
              { role, emailHint: emailHint.trim() || null },
              {
                onSuccess: (invitation) => {
                  setCreated(invitation);
                  setEmailHint('');
                }
              }
            );
          }}
        >
          <div className="space-y-1.5">
            <Label htmlFor="invite-email">E-mail (optional)</Label>
            <Input
              id="invite-email"
              type="email"
              value={emailHint}
              onChange={(event) => setEmailHint(event.target.value)}
              placeholder="name@example.com"
            />
          </div>
          <div className="space-y-1.5">
            <Label htmlFor="invite-role">Role</Label>
            <select
              id="invite-role"
              value={role}
              onChange={(event) => setRole(event.target.value as Role)}
              className="h-8 w-full rounded-lg border bg-background px-2 text-sm"
            >
              <option value="Member">Member</option>
              <option value="Owner">Owner</option>
            </select>
          </div>
          <Button type="submit" disabled={create.isPending}>
            Create link
          </Button>
        </form>
        <ErrorNotice error={create.error} />
        {created && <CopyLink link={created.link} expiresAt={created.expiresAt} />}
      </CardContent>
    </Card>
  );
}
