import { useQueryClient } from '@tanstack/react-query';
import { useApiMutation, useGet } from '@/hooks/core';
import { apiRequest } from '@/lib/api';
import { sessionKey } from '@/hooks/data/session';
import type { CreatedInvitation } from '@/hooks/data/invitations';

export interface TenantSummary {
  id: string;
  name: string;
  createdAt: string;
  memberCount: number;
  pendingInvitations: number;
}

export interface CreatedFamily {
  tenantId: string;
  name: string;
  ownerInvitation: CreatedInvitation | null;
}

const tenantsKey = ['admin', 'tenants'] as const;

/** Metadata only: the administrator never sees a family's data. */
export function useAdminTenants() {
  return useGet<TenantSummary[]>(tenantsKey, '/api/admin/tenants');
}

export function useCreateFamily() {
  const queryClient = useQueryClient();
  return useApiMutation(
    (variables: { name: string; owner: 'Me' | 'Invite' }) =>
      apiRequest<CreatedFamily>('POST', '/api/admin/tenants', { body: variables }),
    async () => {
      await queryClient.invalidateQueries({ queryKey: tenantsKey });
      await queryClient.invalidateQueries({ queryKey: sessionKey });
    }
  );
}

export function useRevokeOwnerInvitation() {
  const queryClient = useQueryClient();
  return useApiMutation(
    ({ tenantId, invitationId }: { tenantId: string; invitationId: string }) =>
      apiRequest<void>('DELETE', `/api/admin/tenants/${tenantId}/invitations/${invitationId}`),
    () => queryClient.invalidateQueries({ queryKey: tenantsKey })
  );
}
