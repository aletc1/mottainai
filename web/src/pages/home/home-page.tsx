import { useMemo } from 'react';
import { Link } from 'react-router';
import { ErrorNotice } from '@/components/error-notice';
import { NatureSplit } from '@/components/dashboard/nature-split';
import { InstallPrompt } from '@/components/install-prompt';
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { useDashboardOverview, type CurrencyOverview } from '@/hooks/data/dashboard';
import { useSession } from '@/hooks/data/session';
import { useTree } from '@/hooks/data/trees';
import { movementsLink, useDashboardFilters } from '@/hooks/use-dashboard-filters';
import { buildColorMap } from '@/lib/colors';
import { formatMoney, formatPercent } from '@/lib/format';
import { contains } from '@/lib/period';
import { ConnectionsCard } from '@/pages/home/connections-card';
import { KpiGrid } from '@/pages/home/kpi-grid';
import { MonthlyChart } from '@/pages/home/monthly-chart';
import { TopCategories } from '@/pages/home/top-categories';

function HomeSkeleton() {
  return (
    <div className="space-y-4" aria-busy="true" aria-label="Loading the summary">
      <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
        {[0, 1, 2, 3].map((n) => (
          <Skeleton key={n} className="h-28" />
        ))}
      </div>
      <Skeleton className="h-72 w-full" />
      <div className="grid gap-4 lg:grid-cols-2">
        <Skeleton className="h-56" />
        <Skeleton className="h-56" />
      </div>
    </div>
  );
}

/** "How are we doing this month?": the figures, the last twelve months, the biggest categories and the state of the banks, for the period and holder in the address. */
export function HomePage() {
  const { data: session } = useSession();
  const { period, holder, search, api, today } = useDashboardFilters();
  const hasFamily = Boolean(session?.tenant);
  const overview = useDashboardOverview(api, hasFamily);
  const { data: categories } = useTree('categories', true);
  const colors = useMemo(
    () => buildColorMap((categories ?? []).map((n) => ({ id: n.id, parentId: n.parentId, color: n.color }))),
    [categories]
  );

  const running = contains(period, today);
  const title = period.kind === 'month' && running ? 'How are we doing this month?' : `How did we do · ${period.label}`;
  const exploreLink = (nodeId: string | null) => {
    const params = new URLSearchParams(search);
    params.set('node', nodeId ?? 'uncategorised');
    return `/explore?${params.toString()}`;
  };

  return (
    <div className="space-y-6">
      <div className="space-y-1">
        <h1 className="text-2xl font-semibold tracking-tight">{session?.tenant?.name ?? 'Welcome'}</h1>
        {hasFamily && (
          <h2 className="text-lg text-muted-foreground">
            {title}
            {running && period.kind === 'month'
              ? ` · day ${Number(today.slice(8))} of ${Number(period.to.slice(8))}`
              : ''}
          </h2>
        )}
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

      <ErrorNotice error={overview.error} />
      {overview.isPending && hasFamily && <HomeSkeleton />}

      {overview.data && overview.data.currencies.length === 0 && (
        <Alert>
          <AlertTitle>No movements in this period</AlertTitle>
          <AlertDescription>
            {overview.data.historyStart
              ? 'Try another period. The history starts on ' + overview.data.historyStart + '.'
              : 'Connect a bank and the first import will fill this in.'}{' '}
            <Link to="/banks" className="underline underline-offset-4">
              Banks
            </Link>
          </AlertDescription>
        </Alert>
      )}

      {overview.data?.currencies.map((block: CurrencyOverview) => {
        const { currency, period: flow, pending } = block;
        const uncategorisedShare = flow.spending > 0 ? flow.uncategorisedSpending / flow.spending : 0;
        return (
          <section
            key={currency}
            className="space-y-4"
            aria-label={overview.data.currencies.length > 1 ? `Figures in ${currency}` : undefined}
          >
            {overview.data.currencies.length > 1 && <h3 className="text-lg font-medium">{currency}</h3>}
            <KpiGrid overview={block} inProgress={overview.data.inProgress} />

            <div className="space-y-1 text-sm text-muted-foreground">
              {pending.count > 0 && (
                <p>
                  {pending.count} pending {pending.count === 1 ? 'movement' : 'movements'} ·{' '}
                  {formatMoney(pending.net, currency)} not counted yet{' '}
                  <Link
                    to={movementsLink(period, holder, { status: 'Pending' })}
                    className="underline underline-offset-4"
                  >
                    See them
                  </Link>
                </p>
              )}
              {uncategorisedShare >= 0.01 && (
                <p>
                  {formatPercent(uncategorisedShare)} of the spending has no category yet{' '}
                  <Link
                    to={movementsLink(period, holder, { uncategorised: 'true', sign: 'debit' })}
                    className="underline underline-offset-4"
                  >
                    Classify it
                  </Link>
                </p>
              )}
            </div>

            <Card>
              <CardContent>
                <MonthlyChart series={block.series} currency={currency} />
              </CardContent>
            </Card>

            <div className="grid gap-4 lg:grid-cols-2">
              <Card>
                <CardHeader>
                  <CardTitle>Top categories</CardTitle>
                </CardHeader>
                <CardContent>
                  <TopCategories
                    categories={block.topCategories}
                    currency={currency}
                    colors={colors}
                    inProgress={overview.data.inProgress}
                    linkTo={exploreLink}
                  />
                </CardContent>
              </Card>
              <div className="space-y-4">
                <Card>
                  <CardHeader>
                    <CardTitle>Fixed, essential, discretionary</CardTitle>
                  </CardHeader>
                  <CardContent>
                    <NatureSplit nature={block.nature} currency={currency} />
                  </CardContent>
                </Card>
              </div>
            </div>
          </section>
        );
      })}

      {hasFamily && (
        <Card>
          <CardHeader>
            <CardTitle>Banks</CardTitle>
          </CardHeader>
          <CardContent>
            <ConnectionsCard />
          </CardContent>
        </Card>
      )}
      <InstallPrompt />
    </div>
  );
}
