import { Link } from 'react-router';
import { Badge } from '@/components/ui/badge';
import { useBankConnections } from '@/hooks/data/banks';
import { formatAgo } from '@/lib/format';
import { ConnectionStatusBadge } from '@/pages/banks/connection-status';

/** The banks and how they are doing, from the S7 statuses: what needs a person is also in the banner above. */
export function ConnectionsCard() {
  const { data, isPending, error } = useBankConnections();

  if (isPending) return <p className="text-sm text-muted-foreground">Loading…</p>;
  if (error) return <p className="text-sm text-muted-foreground">Connections could not be loaded.</p>;
  if (data.length === 0) {
    return (
      <p className="text-sm text-muted-foreground">
        No bank connected yet.{' '}
        <Link to="/banks" className="underline underline-offset-4">
          Connect one
        </Link>
        .
      </p>
    );
  }

  const last =
    data
      .map((c) => c.lastSyncAt)
      .filter((v): v is string => !!v)
      .sort()
      .at(-1) ?? null;
  return (
    <div className="space-y-3">
      <p className="text-sm text-muted-foreground">Last synchronisation {formatAgo(last)}</p>
      <ul className="space-y-2">
        {data.map((connection) => (
          <li key={connection.id} className="flex items-center justify-between gap-2 text-sm">
            <Link to={`/banks/${connection.id}`} className="truncate hover:underline">
              {connection.aspspName}
            </Link>
            {connection.status === 'Active' ? (
              <Badge variant="secondary">Active</Badge>
            ) : (
              <ConnectionStatusBadge connection={connection} />
            )}
          </li>
        ))}
      </ul>
    </div>
  );
}
