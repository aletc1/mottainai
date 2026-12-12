import { Link } from 'react-router';
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Card, CardAction, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { useHealth, type HealthState } from '@/hooks/data/health';
import { useSession } from '@/hooks/data/session';

const badgeVariant: Record<HealthState, 'default' | 'secondary' | 'destructive'> = {
  Healthy: 'default',
  Degraded: 'secondary',
  Unhealthy: 'destructive'
};

export function HomePage() {
  const { data: session } = useSession();
  const { data, error, isPending, isFetching, refetch } = useHealth();

  return (
    <div className="space-y-6">
      <div className="space-y-1">
        <h1 className="text-3xl font-semibold tracking-tight">{session?.tenant?.name ?? 'Welcome'}</h1>
        <p className="text-muted-foreground">
          {session?.tenant
            ? 'Everyone in your family sees the same data. There is nothing to show yet: banks and transactions arrive in the next sessions.'
            : 'You are signed in as the platform administrator.'}
        </p>
      </div>

      {session && !session.tenant && (
        <Alert>
          <AlertTitle>No family yet</AlertTitle>
          <AlertDescription>
            <Link to="/admin" className="underline underline-offset-4">
              Create a family in Administration
            </Link>
            , as its Owner or by inviting someone.
          </AlertDescription>
        </Alert>
      )}

      <Card>
        <CardHeader>
          <CardTitle>System status</CardTitle>
          <CardDescription>Result of GET /api/health, including the PostgreSQL connection.</CardDescription>
          <CardAction>
            <Button variant="outline" size="sm" onClick={() => void refetch()} disabled={isFetching}>
              {isFetching ? 'Checking…' : 'Refresh'}
            </Button>
          </CardAction>
        </CardHeader>
        <CardContent>
          {isPending && <Skeleton className="h-20 w-full" />}

          {error && (
            <Alert variant="destructive">
              <AlertTitle>Cannot reach the API</AlertTitle>
              <AlertDescription>{error.message}</AlertDescription>
            </Alert>
          )}

          {data && (
            <div className="space-y-4">
              <div className="flex items-center gap-3">
                <Badge variant={badgeVariant[data.status]}>{data.status}</Badge>
                <span className="text-sm text-muted-foreground">{data.totalDurationMs.toFixed(0)} ms</span>
              </div>
              <ul className="divide-y rounded-lg border">
                {data.checks.map((check) => (
                  <li key={check.name} className="flex items-center justify-between px-3 py-2 text-sm">
                    <span className="font-mono">{check.name}</span>
                    <Badge variant={badgeVariant[check.status]}>{check.status}</Badge>
                  </li>
                ))}
              </ul>
            </div>
          )}
        </CardContent>
      </Card>
    </div>
  );
}
