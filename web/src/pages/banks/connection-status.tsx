import { Badge } from '@/components/ui/badge';
import type { BankConnection } from '@/hooks/data/banks';

function retryAt(value: string | null) {
  if (!value) return '';
  return new Date(value).toLocaleTimeString(undefined, { hour: '2-digit', minute: '2-digit' });
}

export function ConnectionStatusBadge({ connection }: { connection: BankConnection }) {
  switch (connection.status) {
    case 'Active':
      return <Badge>Active</Badge>;
    case 'Expiring':
      return <Badge variant="outline">Expires in {connection.daysLeft} d</Badge>;
    case 'ExpiringSoon':
      return <Badge variant="destructive">Expires in {connection.daysLeft} d</Badge>;
    case 'RateLimited':
      return <Badge variant="outline">Rate-limited, retry {retryAt(connection.nextAttemptAt)}</Badge>;
    default:
      return <Badge variant="destructive">{connection.status}</Badge>;
  }
}
