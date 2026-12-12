import { useState } from 'react';
import { Link, useParams } from 'react-router';
import { ChangeSetPanel } from '@/components/change-set-panel';
import { ErrorNotice } from '@/components/error-notice';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Skeleton } from '@/components/ui/skeleton';
import { useChangeSets } from '@/hooks/data/changeSets';
import { formatDateTime } from '@/lib/format';
import { isGuid } from '@/lib/utils';
import { NotFoundPage } from '@/pages/not-found/not-found-page';

const kindLabel: Record<string, string> = {
  RuleApply: 'Rule applied to history',
  RulesApplyAll: 'All rules run',
  Reclassify: 'Bulk change',
  Manual: 'Manual change',
  PostSync: 'After a sync',
  Merge: 'Merge'
};

/** Every change to many movements, newest first: open one to see what moved, and undo it while nothing has changed since. */
export function ChangeSetsPage() {
  const [page, setPage] = useState(1);
  const { data, isPending, error } = useChangeSets(page);
  const pages = data ? Math.max(1, Math.ceil(data.total / data.pageSize)) : 1;

  return (
    <div className="space-y-6">
      <div className="space-y-1">
        <h1 className="text-2xl font-semibold tracking-tight">Change history</h1>
        <p className="max-w-2xl text-sm text-muted-foreground">
          Every change of categories, tags or types is recorded here with what it was before. Drafts expire after 15
          minutes if nobody applies them.
        </p>
      </div>
      <ErrorNotice error={error} />
      {isPending && <Skeleton className="h-48 w-full" />}
      {data && (
        <>
          <ul className="divide-y rounded-lg border">
            {data.items.map((c) => (
              <li key={c.id} className="flex flex-wrap items-center gap-2 px-3 py-2 text-sm">
                <Link to={`/change-sets/${c.id}`} className="font-medium hover:underline">
                  {kindLabel[c.kind] ?? c.kind}
                </Link>
                <Badge variant={c.status === 'Applied' ? 'default' : 'outline'}>{c.status}</Badge>
                <span className="text-muted-foreground">
                  {c.itemCount} movement{c.itemCount === 1 ? '' : 's'} · {c.origin} · {formatDateTime(c.createdAt)}
                </span>
              </li>
            ))}
          </ul>
          {data.items.length === 0 && (
            <p className="text-sm text-muted-foreground">Nothing has been changed in bulk yet.</p>
          )}
          <div className="flex items-center justify-between gap-2">
            <Button variant="outline" size="sm" disabled={page <= 1} onClick={() => setPage(page - 1)}>
              Previous
            </Button>
            <span className="text-sm text-muted-foreground">
              Page {page} of {pages}
            </span>
            <Button variant="outline" size="sm" disabled={page >= pages} onClick={() => setPage(page + 1)}>
              Next
            </Button>
          </div>
        </>
      )}
    </div>
  );
}

export function ChangeSetPage() {
  const { id } = useParams();
  if (!isGuid(id)) return <NotFoundPage />;
  return (
    <div className="space-y-6">
      <p className="text-sm text-muted-foreground">
        <Link to="/change-sets" className="hover:underline">
          Change history
        </Link>
      </p>
      <ChangeSetPanel id={id} />
    </div>
  );
}
