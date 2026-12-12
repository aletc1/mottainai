import { useQueryClient } from '@tanstack/react-query';
import { useApiMutation, useGet } from '@/hooks/core';
import { apiRequest } from '@/lib/api';

export type ConnectorStatus = 'PendingKey' | 'PendingValidation' | 'Active' | 'Deleted';

export interface Connector {
  id: string;
  name: string;
  ownerUserId: string;
  ownerName: string | null;
  status: ConnectorStatus;
  accountCapacity: number;
  accountsUsed: number;
  connectionCount: number;
  hasKey: boolean;
  isMine: boolean;
  canDelete: boolean;
  createdAt: string;
  accountsFree: number;
}

export interface ConnectorSetup {
  redirectUrls: string[];
  defaultCapacity: number;
  sandboxAllowed: boolean;
}

export const connectorsKey = ['connectors'] as const;

export function useConnectors() {
  return useGet<Connector[]>(connectorsKey, '/api/connectors');
}

export function useConnectorSetup() {
  return useGet<ConnectorSetup>(['connectors', 'setup'], '/api/connectors/setup');
}

function useRefresh() {
  const queryClient = useQueryClient();
  return () => queryClient.invalidateQueries({ queryKey: connectorsKey });
}

export function useCreateConnector() {
  const refresh = useRefresh();
  return useApiMutation(
    (body: { name: string; capacity: number | null }) => apiRequest<Connector>('POST', '/api/connectors', { body }),
    refresh
  );
}

export function useCreateConnectorKey() {
  const refresh = useRefresh();
  return useApiMutation((id: string) => apiRequest<Connector>('POST', `/api/connectors/${id}/key`), refresh);
}

/** The fallback: a private key the person already registered, sent as a file. It is read by the server into memory and wiped. */
export function useImportConnectorKey() {
  const refresh = useRefresh();
  return useApiMutation(({ id, file }: { id: string; file: File }) => {
    const body = new FormData();
    body.append('file', file);
    return apiRequest<Connector>('POST', `/api/connectors/${id}/key/import`, { body });
  }, refresh);
}

export function useValidateConnector() {
  const refresh = useRefresh();
  return useApiMutation(
    ({ id, applicationId }: { id: string; applicationId: string }) =>
      apiRequest<Connector>('POST', `/api/connectors/${id}/validate`, { body: { applicationId } }),
    refresh
  );
}

export function useDeleteConnector() {
  const queryClient = useQueryClient();
  return useApiMutation(
    ({ id, deleteData }: { id: string; deleteData: boolean }) =>
      apiRequest<void>('DELETE', `/api/connectors/${id}?data=${deleteData ? 'delete' : 'keep'}`),
    () => queryClient.invalidateQueries()
  );
}
