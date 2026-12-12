import { Badge } from '@/components/ui/badge';
import type { BankConnection } from '@/hooks/data/banks';

export function ConnectionStatusBadge({ connection }: { connection: BankConnection }) {
  if (connection.status === 'Active') return <Badge>Active</Badge>;
  if (connection.status === 'Expiring') {
    return <Badge variant="outline">Expires in {connection.daysLeft} d</Badge>;
  }
  return <Badge variant="destructive">{connection.status}</Badge>;
}
