import { useState } from 'react';
import { Link, useParams } from 'react-router';
import { ChangeSetPanel } from '@/components/change-set-panel';
import { ErrorNotice } from '@/components/error-notice';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Skeleton } from '@/components/ui/skeleton';
import { useChangeSets } from '@/hooks/data/changeSets';
import { formatDateTime } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';
import { isGuid } from '@/lib/utils';
import { NotFoundPage } from '@/pages/not-found/not-found-page';

/** Every change to many movements, newest first: open one to see what moved, and undo it while nothing has changed since. */
export function ChangeSetsPage() {
  const t = useT();
  const cs = t.changeSets;
  const [page, setPage] = useState(1);
  const { data, isPending, error } = useChangeSets(page);
  const pages = data ? Math.max(1, Math.ceil(data.total / data.pageSize)) : 1;

  return (
    <div className="space-y-6">
      <div className="space-y-1">
        <h1 className="text-2xl font-semibold tracking-tight">{cs.title}</h1>
        <p className="max-w-2xl text-sm text-muted-foreground">{cs.intro}</p>
      </div>
      <ErrorNotice error={error} />
      {isPending && <Skeleton className="h-48 w-full" />}
      {data && (
        <>
          <ul className="divide-y rounded-lg border">
            {data.items.map((c) => (
              <li key={c.id} className="flex flex-wrap items-center gap-2 px-3 py-2 text-sm">
                <Link to={`/change-sets/${c.id}`} className="font-medium hover:underline">
                  {cs.kind[c.kind] ?? c.kind}
                </Link>
                <Badge variant={c.status === 'Applied' ? 'default' : 'outline'}>
                  {cs.status[c.status] ?? c.status}
                </Badge>
                <span className="text-muted-foreground">
                  {cs.movements(c.itemCount)} · {cs.origin[c.origin] ?? c.origin} · {formatDateTime(c.createdAt)}
                </span>
              </li>
            ))}
          </ul>
          {data.items.length === 0 && <p className="text-sm text-muted-foreground">{cs.empty}</p>}
          <div className="flex items-center justify-between gap-2">
            <Button variant="outline" size="sm" disabled={page <= 1} onClick={() => setPage(page - 1)}>
              {cs.previous}
            </Button>
            <span className="text-sm text-muted-foreground">{cs.page(page, pages)}</span>
            <Button variant="outline" size="sm" disabled={page >= pages} onClick={() => setPage(page + 1)}>
              {cs.next}
            </Button>
          </div>
        </>
      )}
    </div>
  );
}

export function ChangeSetPage() {
  const t = useT();
  const { id } = useParams();
  if (!isGuid(id)) return <NotFoundPage />;
  return (
    <div className="space-y-6">
      <p className="text-sm text-muted-foreground">
        <Link to="/change-sets" className="hover:underline">
          {t.changeSets.title}
        </Link>
      </p>
      <ChangeSetPanel id={id} />
    </div>
  );
}
