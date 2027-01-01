import { useQueryClient } from '@tanstack/react-query';
import { useApiMutation, useGet } from '@/hooks/core';
import { apiRequest } from '@/lib/api';

export type CycleStatus = 'Matched' | 'Differs' | 'NoDetail';

/** A bill that no longer counts and what the card's movements say about it. */
export interface CardCharge {
  date: string;
  charged: number;
  purchases: number;
  status: CycleStatus;
  from: string | null;
  to: string | null;
}

export interface ImportedCard {
  id: string;
  name: string;
  settlementAccountId: string | null;
  settlementText: string;
  purchasesFrom: string | null;
  chargesIgnoredFrom: string | null;
  currency: string;
  movements: number;
  firstMovement: string | null;
  lastMovement: string | null;
  charges: CardCharge[];
}

export interface CardImport {
  rows: number;
  new: number;
  alreadyPresent: number;
  skipped: number;
  firstDate: string;
  lastDate: string;
  purchases: number;
  refunds: number;
  purchasesFrom: string;
  chargesIgnoredFrom: string;
  /** False: no charge in the paying account carries the card's text, so the purchases would count on top of the bill. */
  billFound: boolean;
  fits: boolean;
  charges: CardCharge[];
  saved: boolean;
}

export interface StatementUpload {
  file: File;
  purchasesFrom: string;
  chargesIgnoredFrom: string;
  save: boolean;
}

export function useCard(id: string) {
  return useGet<ImportedCard>(['cards', id], `/api/cards/${encodeURIComponent(id)}`);
}

export function useCreateCard() {
  const queryClient = useQueryClient();
  return useApiMutation(
    (body: { settlementAccountId: string; name: string; settlementText: string }) =>
      apiRequest<{ id: string }>('POST', '/api/cards', { body }),
    () => queryClient.invalidateQueries()
  );
}

export function useUpdateCard(id: string) {
  const queryClient = useQueryClient();
  return useApiMutation(
    (body: { name: string; settlementText: string; purchasesFrom: string | null; chargesIgnoredFrom: string | null }) =>
      apiRequest<void>('PUT', `/api/cards/${encodeURIComponent(id)}`, { body }),
    () => queryClient.invalidateQueries()
  );
}

export function useDeleteCard(id: string) {
  const queryClient = useQueryClient();
  return useApiMutation(
    () => apiRequest<void>('DELETE', `/api/cards/${encodeURIComponent(id)}`),
    () => queryClient.invalidateQueries()
  );
}

/** A preview (`save: false`) changes nothing; the same file and dates with `save: true` import it. */
export function useImportStatement(id: string) {
  const queryClient = useQueryClient();
  return useApiMutation<StatementUpload, CardImport>(
    ({ file, purchasesFrom, chargesIgnoredFrom, save }) => {
      const body = new FormData();
      body.set('file', file);
      if (purchasesFrom) body.set('purchasesFrom', purchasesFrom);
      if (chargesIgnoredFrom) body.set('chargesIgnoredFrom', chargesIgnoredFrom);
      return apiRequest<CardImport>('POST', `/api/cards/${encodeURIComponent(id)}/imports${save ? '' : '/preview'}`, {
        body
      });
    },
    (result) => (result.saved ? queryClient.invalidateQueries() : undefined)
  );
}
