import type { Member } from '@/hooks/data/members';
import type { TransactionFilters } from '@/hooks/data/transactions';
import type { TreeNode } from '@/hooks/data/trees';
import { formatDate } from '@/lib/format';
import type { NatureKey } from '@/lib/nature';
import type { Messages } from '@/lib/i18n/messages';

export interface Chip {
  key: keyof TransactionFilters;
  label: string;
}

/** The filters in force as readable chips, each of which clears its own filter: what a chart sent a person here to look at, said in words. */
export function activeChips(
  filters: TransactionFilters,
  names: { categories: TreeNode[] | undefined; tags: TreeNode[] | undefined; members: Member[] | undefined },
  t: Messages
): Chip[] {
  const c = t.explore.chips;
  const chips: Chip[] = [];
  const category = names.categories?.find((n) => n.id === filters.categoryId);
  if (filters.categoryId) chips.push({ key: 'categoryId', label: c.category(category?.path ?? '…') });
  if (filters.uncategorised === 'true') chips.push({ key: 'uncategorised', label: c.uncategorised });
  const tag = names.tags?.find((n) => n.id === filters.tagId);
  if (filters.tagId) chips.push({ key: 'tagId', label: c.tag(tag?.path ?? '…') });
  if (filters.joint === 'true') chips.push({ key: 'joint', label: c.joint });
  if (filters.holderId) {
    const member = names.members?.find((m) => m.userId === filters.holderId);
    chips.push({
      key: 'holderId',
      label: c.holder(member?.isCurrent ? c.me : (member?.displayName ?? member?.email ?? c.aMember))
    });
  }
  if (filters.from || filters.to) {
    // Clearing the period clears both ends.
    chips.push({
      key: 'from',
      label: c.period(filters.from ? formatDate(filters.from) : '…', filters.to ? formatDate(filters.to) : '…')
    });
  }
  if (filters.status) chips.push({ key: 'status', label: c.status(c.statuses[filters.status] ?? filters.status) });
  if (filters.nature)
    chips.push({ key: 'nature', label: c.nature(t.dashboard.nature[filters.nature as NatureKey] ?? filters.nature) });
  if (filters.sign) chips.push({ key: 'sign', label: filters.sign === 'debit' ? c.moneyOut : c.moneyIn });
  if (filters.q) chips.push({ key: 'q', label: c.text(filters.q) });
  return chips;
}
