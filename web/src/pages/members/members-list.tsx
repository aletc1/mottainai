import { useState } from 'react';
import { ErrorNotice } from '@/components/error-notice';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { useChangeMemberRole, useMembers, useRemoveMember } from '@/hooks/data/members';
import type { Role } from '@/hooks/data/session';
import { formatDay } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';

export function MembersList() {
  const t = useT();
  const m = t.members;
  const members = useMembers();
  const changeRole = useChangeMemberRole();
  const remove = useRemoveMember();
  // Removing someone is two taps: the first only arms the button.
  const [armed, setArmed] = useState<string | null>(null);

  return (
    <Card>
      <CardHeader>
        <CardTitle>{m.list.title}</CardTitle>
        <CardDescription>{m.list.description}</CardDescription>
      </CardHeader>
      <CardContent className="space-y-3">
        {members.isPending && <Skeleton className="h-24 w-full" />}
        <ErrorNotice error={members.error ?? changeRole.error ?? remove.error} />
        <ul className="divide-y rounded-lg border">
          {members.data?.map((member) => (
            <li key={member.userId} className="flex flex-wrap items-center gap-3 px-3 py-2 text-sm">
              <div className="min-w-0 flex-1">
                <p className="truncate font-medium">
                  {member.displayName ?? member.email ?? m.list.fallbackName}{' '}
                  {member.isCurrent && <span className="text-muted-foreground">{m.list.you}</span>}
                </p>
                <p className="truncate text-xs text-muted-foreground">
                  {m.list.meta(member.email, member.providers.join(', '), formatDay(member.since))}
                </p>
              </div>
              <select
                aria-label={m.list.roleOf(member.displayName ?? member.email)}
                value={member.role}
                disabled={changeRole.isPending}
                onChange={(event) => changeRole.mutate({ userId: member.userId, role: event.target.value as Role })}
                className="h-8 rounded-lg border bg-background px-2 text-sm"
              >
                <option value="Member">{m.roles.Member}</option>
                <option value="Owner">{m.roles.Owner}</option>
              </select>
              {member.role === 'Owner' && <Badge variant="secondary">{m.roles.Owner}</Badge>}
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
                    {m.list.confirmRemoval}
                  </Button>
                ) : (
                  <Button variant="outline" size="sm" onClick={() => setArmed(member.userId)}>
                    {m.list.remove}
                  </Button>
                ))}
            </li>
          ))}
        </ul>
      </CardContent>
    </Card>
  );
}
