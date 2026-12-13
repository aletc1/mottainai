import { Navigate, Outlet, useLocation } from 'react-router';
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert';
import { OfflinePage } from '@/components/offline-page';
import { Skeleton } from '@/components/ui/skeleton';
import { useSession } from '@/hooks/data/session';
import { useT } from '@/lib/i18n/use-t';

function Loading() {
  return (
    <div className="mx-auto max-w-3xl space-y-4 px-4 py-10">
      <Skeleton className="h-8 w-48" />
      <Skeleton className="h-32 w-full" />
    </div>
  );
}

/** Everything behind this needs a signed-in person; signed out goes to the login page and comes back here afterwards. */
export function RequireAuth() {
  const { data, isPending, isError } = useSession();
  const t = useT();
  const location = useLocation();

  if (isPending) return <Loading />;
  if (isError && !navigator.onLine) return <OfflinePage />;
  if (isError) {
    return (
      <div className="mx-auto max-w-3xl px-4 py-10">
        <Alert variant="destructive">
          <AlertTitle>{t.common.serverUnreachableTitle}</AlertTitle>
          <AlertDescription>{t.common.serverUnreachableBody}</AlertDescription>
        </Alert>
      </div>
    );
  }
  if (!data) {
    const returnUrl = `${location.pathname}${location.search}`;
    return <Navigate to={returnUrl === '/' ? '/login' : `/login?returnUrl=${encodeURIComponent(returnUrl)}`} replace />;
  }

  return <Outlet />;
}

/** The members and invitations pages are for Owners only. */
export function RequireOwner() {
  const { data } = useSession();
  return data?.role === 'Owner' ? <Outlet /> : <Navigate to="/" replace />;
}

export function RequirePlatformAdmin() {
  const { data } = useSession();
  return data?.platformAdmin ? <Outlet /> : <Navigate to="/" replace />;
}
