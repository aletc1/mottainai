import { AlertTriangle } from 'lucide-react';
import { Link } from 'react-router';
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert';
import { useAttention, type AttentionItem } from '@/hooks/data/attention';

function describe(item: AttentionItem): { title: string; to: string; action: string } {
  const bank = item.aspspName ?? 'A bank';
  switch (item.kind) {
    case 'reconnect':
      return { title: `${bank} needs to be reconnected`, to: `/banks/${item.connectionId}`, action: 'Reconnect' };
    case 'expiring':
      return {
        title: `${bank} access expires in ${item.daysLeft} ${item.daysLeft === 1 ? 'day' : 'days'}`,
        to: `/banks/${item.connectionId}`,
        action: 'Renew access'
      };
    case 'failing':
      return {
        title: `${bank} has not synchronised for ${item.count ?? 'several'} attempts${item.code ? ` (${item.code})` : ''}`,
        to: `/banks/${item.connectionId}`,
        action: 'See details'
      };
    case 'review':
      return {
        title: `${item.count} ${item.count === 1 ? 'movement is' : 'movements are'} no longer reported by the bank`,
        to: '/transactions?flag=missing',
        action: 'Review'
      };
  }
}

/** Shown on every signed-in page. The API computes the list, so a connection fixed elsewhere disappears at the next load. */
export function AttentionBanner() {
  const { data } = useAttention();
  if (!data || data.length === 0) return null;

  return (
    <div className="mx-auto w-full max-w-4xl space-y-2 px-4 pt-4" aria-label="Needs attention">
      {data.map((item) => {
        const { title, to, action } = describe(item);
        return (
          <Alert
            key={`${item.kind}-${item.connectionId ?? 'all'}`}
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
