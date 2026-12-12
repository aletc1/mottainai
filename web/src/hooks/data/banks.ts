import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useApiMutation, useGet } from '@/hooks/core';
import { attentionKey } from '@/hooks/data/attention';
import { apiRequest } from '@/lib/api';

export interface Aspsp {
  name: string;
  country: string;
  logoUrl: string | null;
  psuTypes: string[];
  maximumConsentDays: number | null;
  requiresPsuHeaders: boolean;
}

export interface SyncRunSummary {
  id: string;
  status: string;
  trigger: string;
  startedAt: string;
  finishedAt: string | null;
  txNew: number;
  txUpdated: number;
  txSkipped: number;
  txReconciled: number;
  txCancelled: number;
  txMissing: number;
  errorCode: string | null;
}

export type ConnectionStatus = 'Active' | 'Expiring' | 'ExpiringSoon' | 'Expired' | 'Revoked' | 'Error' | 'RateLimited';

export interface BankConnection {
  id: string;
  aspspName: string;
  aspspCountry: string;
  psuType: string | null;
  ownerUserId: string;
  ownerName: string | null;
  connectorId: string;
  connectorName: string;
  status: ConnectionStatus;
  daysLeft: number | null;
  validUntil: string | null;
  lastSyncAt: string | null;
  lastErrorCode: string | null;
  consecutiveFailures: number;
  nextAttemptAt: string | null;
  accountCount: number;
  isMine: boolean;
  canRevoke: boolean;
  latestRun: SyncRunSummary | null;
}

export interface Holder {
  userId: string;
  name: string | null;
  share: number;
}

export interface ConnectionAccount {
  id: string;
  displayName: string | null;
  name: string | null;
  ibanMasked: string | null;
  currency: string;
  kind: string;
  isActive: boolean;
  holders: Holder[];
  importedHere: boolean;
  importedThroughConnectionId: string | null;
  importedThroughOwnerName: string | null;
}

export interface SyncRunAccount {
  accountId: string;
  accountName: string;
  ibanMasked: string | null;
  status: string;
  txNew: number;
  txUpdated: number;
  txSkipped: number;
  txReconciled: number;
  txCancelled: number;
  txMissing: number;
  oldestBookingDate: string | null;
  newestBookingDate: string | null;
  strategy: string | null;
  errorCode: string | null;
  startedAt: string;
  finishedAt: string | null;
}

export interface SyncRunDetail extends SyncRunSummary {
  attempt: number;
  accounts: SyncRunAccount[];
}

export interface BankConnectionDetail {
  connection: BankConnection;
  accounts: ConnectionAccount[];
  runs: SyncRunDetail[];
}

export interface CompletedConnection {
  connectionId: string;
  reconnected: boolean;
  accounts: number;
  duplicateAccounts: number;
  skippedAccounts: number;
}

export const connectionsKey = ['bank-connections'] as const;

export function isRunning(status: string | undefined) {
  return status === 'Queued' || status === 'Running';
}

export function useBankConnections() {
  return useGet<BankConnection[]>(connectionsKey, '/api/bank-connections');
}

/** The connection page polls every few seconds while an import is queued or running. */
export function useBankConnection(id: string) {
  return useQuery<BankConnectionDetail, Error>({
    queryKey: [...connectionsKey, id],
    queryFn: ({ signal }) => apiRequest<BankConnectionDetail>('GET', `/api/bank-connections/${id}`, { signal }),
    refetchInterval: (query) => (isRunning(query.state.data?.runs[0]?.status) ? 3000 : false)
  });
}

export function useAspsps(connectorId: string | undefined, country: string) {
  return useGet<Aspsp[]>(
    ['aspsps', connectorId, country],
    `/api/banks/aspsps?connectorId=${connectorId}&country=${encodeURIComponent(country)}`,
    { enabled: Boolean(connectorId) && country.length === 2 }
  );
}

/** Both return where to send the person to authenticate at the bank. The address is one-time: never stored, never logged. */
export function useStartBankConnection() {
  return useApiMutation((body: { connectorId: string; aspspName: string; country: string; psuType: string }) =>
    apiRequest<{ redirectUrl: string }>('POST', '/api/bank-connections', { body })
  );
}

export function useReconnectBankConnection() {
  return useApiMutation((id: string) =>
    apiRequest<{ redirectUrl: string }>('POST', `/api/bank-connections/${id}/reconnect`)
  );
}

export function useSyncBankConnection() {
  const queryClient = useQueryClient();
  return useApiMutation(
    (id: string) => apiRequest<SyncRunSummary>('POST', `/api/bank-connections/${id}/sync`),
    async () => {
      await queryClient.invalidateQueries({ queryKey: connectionsKey });
      await queryClient.invalidateQueries({ queryKey: attentionKey });
    }
  );
}

export function useRevokeBankConnection() {
  const queryClient = useQueryClient();
  return useApiMutation(
    (id: string) => apiRequest<void>('DELETE', `/api/bank-connections/${id}`),
    () => queryClient.invalidateQueries()
  );
}

export function useCompleteBankConnection() {
  const queryClient = useQueryClient();
  return useApiMutation(
    (body: { code: string; state: string }) =>
      apiRequest<CompletedConnection>('POST', '/api/bank-connections/complete', { body }),
    () => queryClient.invalidateQueries()
  );
}
