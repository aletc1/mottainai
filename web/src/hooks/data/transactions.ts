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
  categoryId: string | null;
  /** The full path of the category, e.g. `Housekeeping/Taxes`; null is uncategorised. */
  categoryPath: string | null;
  movementType: string;
  /** Who decided the classification: `Manual`, `Rule`, `Mcc`, `System`, or null when nobody did. */
  classificationSource: string | null;
  /** A person decided: rules never change the category or the type of this movement. */
  manualLocked: boolean;
  ruleId: string | null;
  /** Set on a bank charge that pays an imported card's bill: it is in no total. */
  cardAccountId?: string | null;
  cardName?: string | null;
  tags: { id: string; path: string; source: 'Manual' | 'Rule' | 'System' }[];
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
  /** `true`: only the accounts that have more than one holder. */
  joint: string;
  from: string;
  to: string;
  q: string;
  status: string;
  flag: string;
  categoryId: string;
  uncategorised: string;
  tagId: string;
  minAmount: string;
  maxAmount: string;
  sign: string;
  movementType: string;
  /** `fixed`, `essential`, `discretionary`, `variable` or `unassigned`: the spending of one part of the dashboard's split. */
  nature: string;
  sort: string;
  ascending: string;
  page: number;
}

/** The filter keys that travel in the address and to the API as they are. */
export const filterKeys = [
  'accountId',
  'holderId',
  'joint',
  'from',
  'to',
  'q',
  'status',
  'flag',
  'categoryId',
  'uncategorised',
  'tagId',
  'minAmount',
  'maxAmount',
  'sign',
  'movementType',
  'nature',
  'sort',
  'ascending'
] as const;

export const pageSize = 50;

export function useTransactions(filters: TransactionFilters) {
  const params = new URLSearchParams();
  for (const key of filterKeys) {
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

/** A filter that matches everything: the base a view narrows by setting the keys it needs. */
export const noFilters: TransactionFilters = {
  accountId: '',
  holderId: '',
  joint: '',
  from: '',
  to: '',
  q: '',
  status: '',
  flag: '',
  categoryId: '',
  uncategorised: '',
  tagId: '',
  minAmount: '',
  maxAmount: '',
  sign: '',
  movementType: '',
  nature: '',
  sort: '',
  ascending: '',
  page: 1
};
