import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { MutationCache, QueryCache, QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { RouterProvider } from 'react-router/dom';
import { ApiError, resetCsrfToken } from '@/lib/api';
import { router } from '@/router';
import { sessionKey } from '@/hooks/data/session';
import { captureInstallPrompt } from '@/lib/pwa';
import { initLanguage } from '@/lib/i18n/language';
import { followSystemTheme } from '@/lib/theme';
import './index.css';

initLanguage();
followSystemTheme();
captureInstallPrompt();

/**
 * Any 401 from the API means the session ended (expired, signed out elsewhere, the member was removed). The session query is set to "signed out" and the route
 * guard sends the person to the login page, which then brings them back here. Done in one place so no page handles it by itself.
 */
function onApiError(error: unknown) {
  if (error instanceof ApiError && error.status === 401) {
    resetCsrfToken();
    queryClient.setQueryData(sessionKey, null);
  }
}

const queryClient: QueryClient = new QueryClient({
  queryCache: new QueryCache({ onError: onApiError }),
  mutationCache: new MutationCache({ onError: onApiError }),
  defaultOptions: {
    queries: {
      // Financial data is fetched fresh; the query cache is never persisted. The one thing kept on the device is the last public list of "En el foco" (lib/stored-focus.ts), written by that page itself.
      retry: 1,
      refetchOnWindowFocus: false
    }
  }
});

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <QueryClientProvider client={queryClient}>
      <RouterProvider router={router} />
    </QueryClientProvider>
  </StrictMode>
);
