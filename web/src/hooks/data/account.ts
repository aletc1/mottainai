import { useQueryClient } from '@tanstack/react-query';
import { useApiMutation } from '@/hooks/core';
import { apiRequest } from '@/lib/api';
import { sessionKey, type Provider } from '@/hooks/data/session';

export function useUnlinkProvider() {
  const queryClient = useQueryClient();
  return useApiMutation(
    (provider: Provider) => apiRequest<void>('DELETE', `/api/account/logins/${provider}`),
    () => queryClient.invalidateQueries({ queryKey: sessionKey })
  );
}

/** Asks the server to link a second provider to this account, then goes through the provider (a top-level navigation: it is a redirect flow). */
export function useLinkProvider() {
  return useApiMutation(async (provider: Provider) => {
    await apiRequest<void>('POST', '/auth/link', { body: { provider } });
    window.location.assign(`/auth/login?provider=${provider}&returnUrl=${encodeURIComponent('/account')}`);
  });
}
