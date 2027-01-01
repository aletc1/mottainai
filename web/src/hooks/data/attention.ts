import { useGet } from '@/hooks/core';
import { useSession } from '@/hooks/data/session';

export type AttentionKind = 'reconnect' | 'expiring' | 'failing' | 'review' | 'card';

/** One thing that needs a person: only ids, counts and technical codes, never bank text. */
export interface AttentionItem {
  kind: AttentionKind;
  severity: 'urgent' | 'warning';
  connectionId: string | null;
  aspspName: string | null;
  daysLeft: number | null;
  code: string | null;
  count: number | null;
  /** The imported card, for `card`. */
  accountId?: string | null;
}

export const attentionKey = ['attention'] as const;

export function useAttention() {
  // A person with no family yet has nothing to attend to, and the endpoint needs a tenant.
  const { data: session } = useSession();
  return useGet<AttentionItem[]>(attentionKey, '/api/attention', { enabled: Boolean(session?.tenant) });
}
