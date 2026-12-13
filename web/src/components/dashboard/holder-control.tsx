import { Users } from 'lucide-react';
import { useDashboardFilters } from '@/hooks/use-dashboard-filters';
import { useMembers } from '@/hooks/data/members';
import { useT } from '@/lib/i18n/use-t';

/** Whose money: everybody, one member (their share of each account, so the members add up to the family) or the shared accounts. */
export function HolderControl() {
  const { holder, setHolder } = useDashboardFilters();
  const { data: members } = useMembers();
  const t = useT().dashboard.holder;

  return (
    <label className="flex items-center gap-1.5 text-sm text-muted-foreground">
      <Users className="size-4" aria-hidden="true" />
      <span className="sr-only">{t.whose}</span>
      <select
        className="h-9 max-w-44 rounded-lg border bg-background px-2 text-sm text-foreground"
        value={holder}
        onChange={(event) => setHolder(event.target.value)}
      >
        <option value="">{t.everyone}</option>
        {members?.map((member) => (
          <option key={member.userId} value={member.userId}>
            {member.isCurrent ? t.me : (member.displayName ?? member.email ?? t.member)}
          </option>
        ))}
        <option value="joint">{t.joint}</option>
      </select>
    </label>
  );
}
