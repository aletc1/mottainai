import { useState } from 'react';
import { ErrorNotice } from '@/components/error-notice';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { useChangeMemberRole, useMembers, useRemoveMember } from '@/hooks/data/members';
import type { Role } from '@/hooks/data/session';

export function MembersList() {
  const members = useMembers();
  const changeRole = useChangeMemberRole();
  const remove = useRemoveMember();
  // Removing someone is two taps: the first only arms the button.
  const [armed, setArmed] = useState<string | null>(null);

  return (
    <Card>
      <CardHeader>
        <CardTitle>Members</CardTitle>
        <CardDescription>
          Everyone here sees all of the family&apos;s data. Only Owners manage members and invitations.
        </CardDescription>
      </CardHeader>
      <CardContent className="space-y-3">
        {members.isPending && <Skeleton className="h-24 w-full" />}
        <ErrorNotice error={members.error ?? changeRole.error ?? remove.error} />
        <ul className="divide-y rounded-lg border">
          {members.data?.map((member) => (
            <li key={member.userId} className="flex flex-wrap items-center gap-3 px-3 py-2 text-sm">
              <div className="min-w-0 flex-1">
                <p className="truncate font-medium">
                  {member.displayName ?? member.email ?? 'Member'}{' '}
                  {member.isCurrent && <span className="text-muted-foreground">(you)</span>}
                </p>
                <p className="truncate text-xs text-muted-foreground">
                  {member.email ?? 'no e-mail'} · {member.providers.join(', ') || 'no sign-in method'} · since{' '}
                  {new Date(member.since).toLocaleDateString()}
                </p>
              </div>
              <select
                aria-label={`Role of ${member.displayName ?? member.email ?? 'member'}`}
                value={member.role}
                disabled={changeRole.isPending}
                onChange={(event) => changeRole.mutate({ userId: member.userId, role: event.target.value as Role })}
                className="h-8 rounded-lg border bg-background px-2 text-sm"
              >
                <option value="Member">Member</option>
                <option value="Owner">Owner</option>
              </select>
              {member.role === 'Owner' && <Badge variant="secondary">Owner</Badge>}
              {!member.isCurrent &&
                (armed === member.userId ? (
                  <Button
                    variant="destructive"
                    size="sm"
                    disabled={remove.isPending}
                    onClick={() => {
                      remove.mutate(member.userId);
                      setArmed(null);
                    }}
                  >
                    Confirm removal
                  </Button>
                ) : (
                  <Button variant="outline" size="sm" onClick={() => setArmed(member.userId)}>
                    Remove
                  </Button>
                ))}
            </li>
          ))}
        </ul>
      </CardContent>
    </Card>
  );
}
