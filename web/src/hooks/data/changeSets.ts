import { useQueryClient } from '@tanstack/react-query';
import { useApiMutation, useGet } from '@/hooks/core';
import { apiRequest } from '@/lib/api';

export type ChangeSetStatus = 'Draft' | 'Applied' | 'Undone' | 'Expired';

export interface CategoryDiff {
  categoryId: string | null;
  currency: string;
  beforeCount: number;
  afterCount: number;
  beforeTotal: number;
  afterTotal: number;
}

export interface ChangeSetSummary {
  items: number;
  categories: CategoryDiff[];
  tags: { tagId: string; added: number; removed: number }[];
  movementTypeChanges: number;
  sample: string[];
}

export interface ChangeSet {
  id: string;
  status: ChangeSetStatus;
  origin: string;
  kind: string;
  authorUserId: string | null;
  ruleId: string | null;
  ruleVersion: number | null;
  syncRunId: string | null;
  itemCount: number;
  skippedCount: number;
  createdAt: string;
  expiresAt: string | null;
  appliedAt: string | null;
  undoneAt: string | null;
  summary: ChangeSetSummary | null;
  skipped: { transactionId: string; code: string }[];
}

export interface ChangeSetItem {
  transactionId: string;
  bookingDate: string;
  amount: number;
  currency: string;
  description: string | null;
  counterpartyName: string | null;
  beforeCategoryId: string | null;
  beforeCategory: string | null;
  afterCategoryId: string | null;
  afterCategory: string | null;
  beforeMovementType: string;
  afterMovementType: string;
  tagsAdded: string[];
  tagsRemoved: string[];
  outcome: string;
}

export interface Page<T> {
  items: T[];
  total: number;
  page: number;
  pageSize: number;
}

/** What a person decides for movements. */
export interface ManualChange {
  categoryId?: string | null;
  movementType?: string | null;
  addTags?: string[];
  removeTags?: string[];
  resetToAutomatic?: boolean;
}

export interface TransactionFilterBody {
  text?: string;
  from?: string;
  to?: string;
  accountId?: string;
  holderId?: string;
  /** Only the accounts that have more than one holder. */
  joint?: boolean;
  categoryId?: string;
  uncategorised?: boolean;
  tagId?: string;
  minAmount?: number;
  maxAmount?: number;
  sign?: string;
  movementType?: string;
  /** The spending of one part of the dashboard's split: fixed, essential, discretionary, variable or unassigned. */
  nature?: string;
  status?: string;
  /** Booked movements the bank stopped returning (the "needs review" filter). */
  missingFromSource?: boolean;
}

export function useChangeSets(page: number) {
  return useGet<Page<ChangeSet>>(['change-sets', 'list', page], `/api/change-sets?page=${page}&pageSize=20`);
}

export function useChangeSet(id: string | null) {
  return useGet<ChangeSet>(['change-sets', id], `/api/change-sets/${encodeURIComponent(id ?? '')}`, {
    enabled: id !== null
  });
}

export function useChangeSetItems(id: string | null, page: number) {
  return useGet<Page<ChangeSetItem>>(
    ['change-sets', id, 'items', page],
    `/api/change-sets/${encodeURIComponent(id ?? '')}/items?page=${page}&pageSize=50`,
    { enabled: id !== null }
  );
}

/** Applying or undoing changes movements, balances of every view and the history, so everything is refreshed. */
export function useChangeSetMutations() {
  const queryClient = useQueryClient();
  const refresh = () => queryClient.invalidateQueries();
  return {
    apply: useApiMutation(
      (id: string) => apiRequest<ChangeSet>('POST', `/api/change-sets/${encodeURIComponent(id)}/apply`),
      refresh
    ),
    undo: useApiMutation(
      (id: string) => apiRequest<ChangeSet>('POST', `/api/change-sets/${encodeURIComponent(id)}/undo`),
      refresh
    ),
    /** Proposes a change for many movements: returns a draft, nothing changes until it is applied. */
    reclassify: useApiMutation(
      (body: { transactionIds?: string[]; filter?: TransactionFilterBody; change: ManualChange }) =>
        apiRequest<ChangeSet>('POST', '/api/change-sets/reclassify', { body })
    ),
    /** One movement, decided by a person: applied at once and recorded. */
    classify: useApiMutation(
      ({ transactionId, change }: { transactionId: string; change: ManualChange }) =>
        apiRequest<ChangeSet>('POST', `/api/change-sets/classify/${encodeURIComponent(transactionId)}`, {
          body: change
        }),
      refresh
    )
  };
}
