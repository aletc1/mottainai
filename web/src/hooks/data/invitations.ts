import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useApiMutation, useGet } from '@/hooks/core';
import { apiRequest } from '@/lib/api';
import type { Role } from '@/hooks/data/session';

export interface Invitation {
  id: string;
  role: Role;
  emailHint: string | null;
  createdAt: string;
  expiresAt: string;
  state: 'Pending' | 'Accepted' | 'Revoked' | 'Expired';
}

/** The link carries the secret in its fragment and is shown once. */
export interface CreatedInvitation {
  id: string;
  role: Role;
  expiresAt: string;
  link: string;
}

export interface InvitationPreview {
  familyName: string;
  role: Role;
  expiresAt: string;
}

const invitationsKey = ['invitations'] as const;

export function useInvitations(enabled = true) {
  return useGet<Invitation[]>(invitationsKey, '/api/invitations', { enabled });
}

export function useCreateInvitation() {
  const queryClient = useQueryClient();
  return useApiMutation(
    (variables: { role: Role; emailHint: string | null }) =>
      apiRequest<CreatedInvitation>('POST', '/api/invitations', { body: variables }),
    () => queryClient.invalidateQueries({ queryKey: invitationsKey })
  );
}

export function useRevokeInvitation() {
  const queryClient = useQueryClient();
  return useApiMutation(
    (id: string) => apiRequest<void>('DELETE', `/api/invitations/${id}`),
    () => queryClient.invalidateQueries({ queryKey: invitationsKey })
  );
}

/**
 * POST /auth/invitation: checks the token of the link and makes the server remember it for the sign-in that follows. The token travels in the body, never
 * in a URL. It is a query only so React Query runs it once per token; it is safe to repeat.
 */
export function useInvitationPreview(token: string) {
  return useQuery<InvitationPreview, Error>({
    queryKey: ['invitation-preview', token],
    queryFn: () => apiRequest<InvitationPreview>('POST', '/auth/invitation', { body: { token } }),
    enabled: token.length > 0,
    retry: false,
    staleTime: Infinity,
    gcTime: 0
  });
}
