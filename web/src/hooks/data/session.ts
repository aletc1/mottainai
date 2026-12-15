import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useNavigate } from 'react-router';
import { useApiMutation } from '@/hooks/core';
import { ApiError, apiRequest, resetCsrfToken } from '@/lib/api';
import { clearStoredFocus } from '@/lib/stored-focus';

export type Role = 'Owner' | 'Member';
export type Provider = 'google' | 'microsoft';

export interface Session {
  user: { id: string; displayName: string | null; email: string | null };
  tenant: { id: string; name: string; timeZone: string } | null;
  role: Role | null;
  providers: Provider[];
  platformAdmin: boolean;
}

export const sessionKey = ['session'] as const;

/** GET /auth/providers: the sign-in methods this deployment has configured. While it loads or if it fails, none are offered. */
export function useAvailableProviders() {
  return useQuery<Provider[], Error>({
    queryKey: ['auth-providers'],
    queryFn: async ({ signal }) =>
      (await apiRequest<{ providers: Provider[] }>('GET', '/auth/providers', { signal })).providers,
    staleTime: 5 * 60_000
  });
}

/** GET /auth/me. Signed out is a normal answer (null), not an error: the route guards decide what to do. */
export function useSession() {
  return useQuery<Session | null, Error>({
    queryKey: sessionKey,
    queryFn: async ({ signal }) => {
      try {
        return await apiRequest<Session>('GET', '/auth/me', { signal });
      } catch (error) {
        if (error instanceof ApiError && error.status === 401) return null;
        throw error;
      }
    },
    retry: false,
    staleTime: 60_000
  });
}

/** Forgets everything held in memory about the previous person. */
function useForgetSession() {
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  return () => {
    resetCsrfToken();
    clearStoredFocus();
    queryClient.clear();
    queryClient.setQueryData(sessionKey, null);
    void navigate('/login', { replace: true });
  };
}

export function useLogout() {
  const forget = useForgetSession();
  return useApiMutation(() => apiRequest<void>('POST', '/auth/logout'), forget);
}

export function useSignOutEverywhere() {
  const forget = useForgetSession();
  return useApiMutation(() => apiRequest<void>('POST', '/auth/logout-all'), forget);
}
