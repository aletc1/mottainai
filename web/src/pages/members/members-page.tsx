import { useT } from '@/lib/i18n/use-t';
import { InvitationsList } from '@/pages/members/invitations-list';
import { InviteForm } from '@/pages/members/invite-form';
import { MembersList } from '@/pages/members/members-list';

/** Owners only (the route guard and the API both enforce it). */
export function MembersPage() {
  const t = useT();
  return (
    <div className="space-y-6">
      <h1 className="text-2xl font-semibold tracking-tight">{t.members.title}</h1>
      <MembersList />
      <InviteForm />
      <InvitationsList />
    </div>
  );
}
