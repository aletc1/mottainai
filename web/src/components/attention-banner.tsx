import { AlertTriangle } from 'lucide-react';
import { Link } from 'react-router';
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert';
import { useAttention, type AttentionItem } from '@/hooks/data/attention';
import { useT } from '@/lib/i18n/use-t';
import type { Messages } from '@/lib/i18n/messages';

function describe(item: AttentionItem, t: Messages): { title: string; to: string; action: string } {
  const a = t.accounts.attention;
  const bank = item.aspspName ?? a.aBank;
  switch (item.kind) {
    case 'reconnect':
      return { title: a.reconnect(bank), to: `/banks/${item.connectionId}`, action: a.reconnectAction };
    case 'expiring':
      return {
        title: a.expiring(bank, item.daysLeft ?? 0),
        to: `/banks/${item.connectionId}`,
        action: a.renewAction
      };
    case 'failing':
      return {
        title: a.failing(bank, item.count, item.code),
        to: `/banks/${item.connectionId}`,
        action: a.failingAction
      };
    case 'card':
      return {
        title: (item.code === 'no-detail' ? t.cards.attention.noDetail : t.cards.attention.differs)(
          item.aspspName ?? ''
        ),
        to: `/cards/${item.accountId}`,
        action: t.cards.attention.action
      };
    case 'review':
      return { title: a.review(item.count ?? 0), to: '/transactions?flag=missing', action: a.reviewAction };
  }
}

/** Shown on every signed-in page. The API computes the list, so a connection fixed elsewhere disappears at the next load. */
export function AttentionBanner() {
  const t = useT();
  const { data } = useAttention();
  if (!data || data.length === 0) return null;

  return (
    <div className="mx-auto w-full max-w-4xl space-y-2 px-4 pt-4" aria-label={t.accounts.attention.label}>
      {data.map((item) => {
        const { title, to, action } = describe(item, t);
        return (
          <Alert
            key={`${item.kind}-${item.connectionId ?? item.accountId ?? 'all'}`}
            variant={item.severity === 'urgent' ? 'destructive' : 'default'}
          >
            <AlertTriangle />
            <AlertTitle>{title}</AlertTitle>
            <AlertDescription>
              <Link to={to} className="underline underline-offset-3">
                {action}
              </Link>
            </AlertDescription>
          </Alert>
        );
      })}
    </div>
  );
}
