import { Badge } from '@/components/ui/badge';
import type { BankConnection } from '@/hooks/data/banks';
import { formatTime } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';

export function ConnectionStatusBadge({ connection }: { connection: BankConnection }) {
  const t = useT().banks.status;

  switch (connection.status) {
    case 'Active':
      return <Badge>{t.active}</Badge>;
    case 'Expiring':
      return <Badge variant="outline">{t.expiresIn(connection.daysLeft)}</Badge>;
    case 'ExpiringSoon':
      return <Badge variant="destructive">{t.expiresIn(connection.daysLeft)}</Badge>;
    case 'RateLimited':
      return <Badge variant="outline">{t.rateLimited(formatTime(connection.nextAttemptAt))}</Badge>;
    default:
      return <Badge variant="destructive">{t.other[connection.status] ?? connection.status}</Badge>;
  }
}
