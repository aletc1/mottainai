import { useState } from 'react';
import { ErrorNotice } from '@/components/error-notice';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { useMembers } from '@/hooks/data/members';
import { useUpdateAccount, type AccountKind, type HolderShare } from '@/hooks/data/accounts';
import type { Holder } from '@/hooks/data/banks';
import { useT } from '@/lib/i18n/use-t';

export interface EditableAccount {
  id: string;
  displayName: string | null;
  kind: string;
  /** Null for a card imported from files, whose kind cannot change. */
  connectionId?: string | null;
  isActive: boolean;
  holders: Holder[];
}

const JOINT = 'joint';
const CUSTOM = 'custom';
const kinds: AccountKind[] = ['Current', 'Card', 'Savings', 'Other'];

function initialChoice(holders: Holder[]): string {
  if (holders.length === 1) return holders[0].userId;
  if (holders.length === 2 && holders.every((h) => h.share === 0.5)) return JOINT;
  return holders.length === 0 ? '' : CUSTOM;
}

/** Alias, who holds it, what kind it is and whether it is imported. A joint account is split 50/50 between the two members of the family. */
export function AccountEditor({ account, onDone }: { account: EditableAccount; onDone?: () => void }) {
  const t = useT();
  const e = t.accounts.editor;
  const { data: members } = useMembers();
  const update = useUpdateAccount();
  const [alias, setAlias] = useState(account.displayName ?? '');
  const [kind, setKind] = useState<AccountKind>(
    kinds.includes(account.kind as AccountKind) ? (account.kind as AccountKind) : 'Current'
  );
  const [isActive, setIsActive] = useState(account.isActive);
  const [choice, setChoice] = useState(initialChoice(account.holders));

  const canBeJoint = members?.length === 2;
  const id = `account-${account.id}`;

  function holdersFor(): HolderShare[] {
    if (choice === JOINT && members) return members.map((m) => ({ userId: m.userId, share: 0.5 }));
    if (choice === CUSTOM) return account.holders.map((h) => ({ userId: h.userId, share: h.share }));
    return choice ? [{ userId: choice, share: 1 }] : [];
  }

  return (
    <form
      className="grid gap-3 sm:grid-cols-2"
      onSubmit={(event) => {
        event.preventDefault();
        update.mutate(
          { id: account.id, alias: alias.trim() || null, kind, isActive, holders: holdersFor() },
          { onSuccess: onDone }
        );
      }}
    >
      <div className="space-y-1.5">
        <Label htmlFor={`${id}-alias`}>{e.name}</Label>
        <Input id={`${id}-alias`} value={alias} maxLength={200} onChange={(event) => setAlias(event.target.value)} />
      </div>
      <div className="space-y-1.5">
        <Label htmlFor={`${id}-holder`}>{e.holder}</Label>
        <select
          id={`${id}-holder`}
          value={choice}
          onChange={(event) => setChoice(event.target.value)}
          className="h-8 w-full rounded-lg border bg-background px-2 text-sm"
          required
        >
          <option value="" disabled>
            {e.choose}
          </option>
          {members?.map((member) => (
            <option key={member.userId} value={member.userId}>
              {member.isCurrent ? e.me : (member.displayName ?? member.email ?? e.member)}
            </option>
          ))}
          {canBeJoint && <option value={JOINT}>{e.joint}</option>}
          {choice === CUSTOM && <option value={CUSTOM}>{e.custom}</option>}
        </select>
      </div>
      <div className="space-y-1.5">
        <Label htmlFor={`${id}-kind`}>{e.type}</Label>
        <select
          id={`${id}-kind`}
          value={kind}
          disabled={account.connectionId === null}
          onChange={(event) => setKind(event.target.value as AccountKind)}
          className="h-8 w-full rounded-lg border bg-background px-2 text-sm"
        >
          {kinds.map((k) => (
            <option key={k} value={k}>
              {t.accounts.kinds[k]}
            </option>
          ))}
        </select>
      </div>
      <label className="flex items-center gap-2 self-end pb-1 text-sm">
        <input type="checkbox" checked={isActive} onChange={(event) => setIsActive(event.target.checked)} />
        {e.active}
      </label>
      <div className="space-y-2 sm:col-span-2">
        <ErrorNotice error={update.error} />
        <div className="flex gap-2">
          <Button type="submit" disabled={update.isPending}>
            {e.save}
          </Button>
          {onDone && (
            <Button type="button" variant="outline" onClick={onDone}>
              {e.cancel}
            </Button>
          )}
        </div>
      </div>
    </form>
  );
}
