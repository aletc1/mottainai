import { Link } from 'react-router';
import { Badge } from '@/components/ui/badge';
import { useBankConnections } from '@/hooks/data/banks';
import { formatAgo } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';
import { ConnectionStatusBadge } from '@/pages/banks/connection-status';

/** The banks and how they are doing, from the S7 statuses: what needs a person is also in the banner above. */
export function ConnectionsCard() {
  const { data, isPending, error } = useBankConnections();
  const t = useT().home.connections;

  if (isPending) return <p className="text-sm text-muted-foreground">{t.loading}</p>;
  if (error) return <p className="text-sm text-muted-foreground">{t.loadError}</p>;
  if (data.length === 0) {
    return (
      <p className="text-sm text-muted-foreground">
        {t.none}{' '}
        <Link to="/banks" className="underline underline-offset-4">
          {t.connectOne}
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
      <p className="text-sm text-muted-foreground">{t.lastSync(formatAgo(last))}</p>
      <ul className="space-y-2">
        {data.map((connection) => (
          <li key={connection.id} className="flex items-center justify-between gap-2 text-sm">
            <Link to={`/banks/${connection.id}`} className="truncate hover:underline">
              {connection.aspspName}
            </Link>
            {connection.status === 'Active' ? (
              <Badge variant="secondary">{t.active}</Badge>
            ) : (
              <ConnectionStatusBadge connection={connection} />
            )}
          </li>
        ))}
      </ul>
    </div>
  );
}
