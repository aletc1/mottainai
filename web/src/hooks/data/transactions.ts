import { useGet } from '@/hooks/core';

export interface Transaction {
  id: string;
  accountId: string;
  accountName: string;
  bookingDate: string;
  valueDate: string | null;
  amount: number;
  currency: string;
  status: 'Booked' | 'Pending' | 'Superseded' | 'Cancelled';
  /** The bank stopped reporting a booked movement: kept, never deleted, and worth a look. */
  missingFromSource: boolean;
  counterpartyName: string | null;
  description: string | null;
}

export interface TransactionPage {
  items: Transaction[];
  total: number;
  page: number;
  pageSize: number;
}

export interface TransactionDetail {
  transaction: Transaction;
  mcc: string | null;
  bankTxCode: string | null;
  bankTxSubCode: string | null;
  entryReference: string | null;
  movementType: string;
  supersededById: string | null;
  importedAt: string;
  updatedAt: string;
}

export interface TransactionFilters {
  accountId: string;
  holderId: string;
  from: string;
  to: string;
  q: string;
  status: string;
  flag: string;
  page: number;
}

export const pageSize = 50;

export function useTransactions(filters: TransactionFilters) {
  const params = new URLSearchParams();
  for (const key of ['accountId', 'holderId', 'from', 'to', 'q', 'status', 'flag'] as const) {
    if (filters[key]) params.set(key, filters[key]);
  }
  params.set('page', String(filters.page));
  params.set('pageSize', String(pageSize));
  return useGet<TransactionPage>(['transactions', params.toString()], `/api/transactions?${params.toString()}`);
}

export function useTransaction(id: string | null) {
  return useGet<TransactionDetail>(['transactions', 'detail', id], `/api/transactions/${id}`, {
    enabled: id !== null
  });
}
