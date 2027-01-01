import { useQueryClient } from '@tanstack/react-query';
import { useApiMutation, useGet } from '@/hooks/core';
import { apiRequest } from '@/lib/api';
import { currentMessages } from '@/lib/i18n/use-t';
import type { Holder } from '@/hooks/data/banks';

export interface Balance {
  type: string;
  amount: number;
  currency: string;
  referenceDate: string | null;
  fetchedAt: string;
}

export type AccountKind = 'Current' | 'Card' | 'Savings' | 'Other';

export interface BankAccount {
  id: string;
  displayName: string | null;
  name: string | null;
  product: string | null;
  ibanMasked: string | null;
  currency: string;
  kind: AccountKind;
  isActive: boolean;
  holders: Holder[];
  /** Null for a card imported from files, whose status is `Imported`. */
  connectionId: string | null;
  bankName: string;
  connectionStatus: string;
  connectionOwnerName: string | null;
  lastImportAt: string | null;
  balance: Balance | null;
  balances: Balance[];
}

export interface AccountSummary {
  accountId: string;
  currency: string;
  month: string;
  bookedCount: number;
  pendingCount: number;
  /** Net of the pending movements, shown apart: totals count booked movements only. */
  pendingNet: number;
  firstDate: string | null;
  lastDate: string | null;
  credits: number;
  debits: number;
  net: number;
  overall: { bookedCount: number; pendingCount: number; oldest: string | null; newest: string | null };
}

export interface HolderShare {
  userId: string;
  share: number;
}

export const accountsKey = ['accounts'] as const;

export function accountLabel(account: Pick<BankAccount, 'displayName' | 'name' | 'product' | 'ibanMasked'>) {
  return (
    account.displayName ??
    account.name ??
    account.product ??
    account.ibanMasked ??
    currentMessages().banks.connection.accountFallback
  );
}

export function useAccounts() {
  return useGet<BankAccount[]>(accountsKey, '/api/accounts');
}

export function useAccountSummary(accountId: string, month: string) {
  return useGet<AccountSummary>(
    [...accountsKey, accountId, 'summary', month],
    `/api/accounts/${accountId}/summary?month=${month}`
  );
}

export function useUpdateAccount() {
  const queryClient = useQueryClient();
  return useApiMutation(
    ({
      id,
      ...body
    }: {
      id: string;
      alias: string | null;
      kind: AccountKind;
      isActive: boolean;
      holders: HolderShare[];
    }) => apiRequest<void>('PUT', `/api/accounts/${id}`, { body }),
    () => queryClient.invalidateQueries()
  );
}
