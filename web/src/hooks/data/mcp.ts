import { useQueryClient } from '@tanstack/react-query';
import { useGet, useApiMutation } from '@/hooks/core';
import { apiRequest } from '@/lib/api';

export interface ConsentContext {
  client: {
    /** Self-asserted by the client: never proof of who it is. */
    name: string;
    source: string;
    /** The host of the client's published identity, when it has one. */
    identifiedBy: string | null;
    /** Where the person is sent back to. */
    redirectHost: string;
  };
  family: { name: string };
  scopes: { name: string; required: boolean }[];
  staysConnected: boolean;
  unverified: boolean;
}

/** The consent screen's data: who is asking, for what, and for which family. `request` is the local `/oauth/authorize?...` URL the server sent the person here with. */
export function useConsentContext(request: string | null) {
  return useGet<ConsentContext>(
    ['mcp-consent', request],
    `/api/oauth/consent?request=${encodeURIComponent(request ?? '')}`,
    { enabled: request !== null }
  );
}

/** Only the authorization endpoint of this very site is a place Approve may go to. */
export function isLocalAuthorizeUrl(url: string): boolean {
  return url.startsWith('/oauth/authorize?') && !url.includes('\\') && !url.startsWith('//');
}

/** Deny goes back to the client's redirect: https, or http on a loopback address for a local app, and nothing else (no javascript:, no data:). */
export function isSafeClientRedirect(url: string): boolean {
  try {
    const parsed = new URL(url);
    if (parsed.protocol === 'https:') return true;
    return parsed.protocol === 'http:' && ['localhost', '127.0.0.1', '[::1]'].includes(parsed.hostname);
  } catch {
    return false;
  }
}

/** Approve, then go back to the authorization endpoint (a top-level navigation: it is a redirect flow, and the consent cookie rides along). */
export function useApproveConsent() {
  return useApiMutation(async (variables: { request: string; scopes: string[] }) => {
    const { redirect } = await apiRequest<{ redirect: string }>('POST', '/api/oauth/consent/approve', {
      body: variables
    });
    if (!isLocalAuthorizeUrl(redirect)) throw new Error('unexpected redirect');
    window.location.assign(redirect);
  });
}

export function useDenyConsent() {
  return useApiMutation(async (request: string) => {
    const { redirect } = await apiRequest<{ redirect: string }>('POST', '/api/oauth/consent/deny', {
      body: { request }
    });
    if (!isSafeClientRedirect(redirect)) throw new Error('unexpected redirect');
    window.location.assign(redirect);
  });
}

export interface ConnectedApp {
  id: string;
  /** Self-asserted by the application: never proof of who it is. */
  clientName: string;
  clientHost: string | null;
  scopes: string[];
  connectedAt: string;
  lastUsedAt: string | null;
}

const connectedAppsKey = ['connected-apps'] as const;

export function useConnectedApps() {
  return useGet<ConnectedApp[]>(connectedAppsKey, '/api/account/connected-apps');
}

/** Ends a connection at once: the application's next call and its next refresh are refused. */
export function useRevokeConnectedApp() {
  const queryClient = useQueryClient();
  return useApiMutation(
    (id: string) => apiRequest<void>('POST', `/api/account/connected-apps/${encodeURIComponent(id)}/revoke`),
    () => queryClient.invalidateQueries({ queryKey: connectedAppsKey })
  );
}
