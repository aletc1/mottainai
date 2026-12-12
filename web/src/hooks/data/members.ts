import { useQueryClient } from '@tanstack/react-query';
import { useApiMutation, useGet } from '@/hooks/core';
import { apiRequest } from '@/lib/api';
import type { Provider, Role } from '@/hooks/data/session';

export interface Member {
  userId: string;
  displayName: string | null;
  email: string | null;
  role: Role;
  providers: Provider[];
  since: string;
  isCurrent: boolean;
}

const membersKey = ['members'] as const;

export function useMembers(enabled = true) {
  return useGet<Member[]>(membersKey, '/api/members', { enabled });
}

export function useChangeMemberRole() {
  const queryClient = useQueryClient();
  return useApiMutation(
    ({ userId, role }: { userId: string; role: Role }) =>
      apiRequest<void>('PUT', `/api/members/${userId}/role`, { body: { role } }),
    () => queryClient.invalidateQueries({ queryKey: membersKey })
  );
}

export function useRemoveMember() {
  const queryClient = useQueryClient();
  return useApiMutation(
    (userId: string) => apiRequest<void>('DELETE', `/api/members/${userId}`),
    () => queryClient.invalidateQueries({ queryKey: membersKey })
  );
}
