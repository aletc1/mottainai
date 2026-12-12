import type { Member } from '@/hooks/data/members';
import type { TransactionFilters } from '@/hooks/data/transactions';
import type { TreeNode } from '@/hooks/data/trees';
import { formatDate } from '@/lib/format';

export interface Chip {
  key: keyof TransactionFilters;
  label: string;
}

/** The filters in force as readable chips, each of which clears its own filter: what a chart sent a person here to look at, said in words. */
export function activeChips(
  filters: TransactionFilters,
  names: { categories: TreeNode[] | undefined; tags: TreeNode[] | undefined; members: Member[] | undefined }
): Chip[] {
  const chips: Chip[] = [];
  const category = names.categories?.find((n) => n.id === filters.categoryId);
  if (filters.categoryId)
    chips.push({ key: 'categoryId', label: `Category: ${category?.path ?? '…'} (and its subcategories)` });
  if (filters.uncategorised === 'true') chips.push({ key: 'uncategorised', label: 'Uncategorised' });
  const tag = names.tags?.find((n) => n.id === filters.tagId);
  if (filters.tagId) chips.push({ key: 'tagId', label: `Tag: ${tag?.path ?? '…'} (and its subtags)` });
  if (filters.joint === 'true') chips.push({ key: 'joint', label: 'Joint accounts' });
  if (filters.holderId) {
    const member = names.members?.find((m) => m.userId === filters.holderId);
    chips.push({
      key: 'holderId',
      label: `Holder: ${member?.isCurrent ? 'Me' : (member?.displayName ?? member?.email ?? 'a member')}`
    });
  }
  if (filters.from || filters.to) {
    // Clearing the period clears both ends.
    chips.push({
      key: 'from',
      label: `Period: ${filters.from ? formatDate(filters.from) : '…'} – ${filters.to ? formatDate(filters.to) : '…'}`
    });
  }
  if (filters.status) chips.push({ key: 'status', label: `Status: ${filters.status}` });
  if (filters.sign) chips.push({ key: 'sign', label: filters.sign === 'debit' ? 'Money out' : 'Money in' });
  if (filters.q) chips.push({ key: 'q', label: `Text: “${filters.q}”` });
  return chips;
}
