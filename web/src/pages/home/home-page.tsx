import { useMemo } from 'react';
import { Link } from 'react-router';
import { ErrorNotice } from '@/components/error-notice';
import { NatureSplit } from '@/components/dashboard/nature-split';
import { InstallPrompt } from '@/components/install-prompt';
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { useBiggestMovements, useDashboardOverview, useMoneyFlow, type CurrencyOverview } from '@/hooks/data/dashboard';
import { useSession } from '@/hooks/data/session';
import { useTree } from '@/hooks/data/trees';
import { movementsLink, useDashboardFilters } from '@/hooks/use-dashboard-filters';
import { buildColorMap } from '@/lib/colors';
import { formatMoney, formatPercent } from '@/lib/format';
import { useT } from '@/lib/i18n/use-t';
import { contains } from '@/lib/period';
import { BiggestMovements } from '@/pages/home/biggest-movements';
import { CustomCards } from '@/pages/home/custom-cards';
import { ConnectionsCard } from '@/pages/home/connections-card';
import { KpiGrid } from '@/pages/home/kpi-grid';
import { MoneyFlow } from '@/pages/home/money-flow';
import { MonthlyChart } from '@/pages/home/monthly-chart';
import { TopCategories } from '@/pages/home/top-categories';

function HomeSkeleton() {
  const t = useT().home;
  return (
    <div className="space-y-4" aria-busy="true" aria-label={t.loadingSummary}>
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
  const t = useT().home;
  const { data: session } = useSession();
  const { period, holder, search, api, today } = useDashboardFilters();
  const hasFamily = Boolean(session?.tenant);
  const overview = useDashboardOverview(api, hasFamily);
  const moneyFlow = useMoneyFlow(api, hasFamily);
  const biggest = useBiggestMovements(api, hasFamily);
  const { data: categories } = useTree('categories', true);
  const colors = useMemo(
    () => buildColorMap((categories ?? []).map((n) => ({ id: n.id, parentId: n.parentId, color: n.color }))),
    [categories]
  );

  const running = contains(period, today);
  const title = period.kind === 'month' && running ? t.titleThisMonth : t.titleOther(period.label);
  const exploreLink = (nodeId: string | null, direction?: 'income') => {
    const params = new URLSearchParams(search);
    params.set('node', nodeId ?? 'uncategorised');
    if (direction) params.set('dir', direction);
    return `/explore?${params.toString()}`;
  };
  const incomeRoot = (() => {
    const params = new URLSearchParams(search);
    params.set('dir', 'income');
    return `/explore?${params.toString()}`;
  })();

  return (
    <div className="space-y-6">
      <div className="space-y-1">
        <h1 className="text-2xl font-semibold tracking-tight">{session?.tenant?.name ?? t.welcome}</h1>
        {hasFamily && (
          <h2 className="text-lg text-muted-foreground">
            {title}
            {running && period.kind === 'month' ? t.dayOf(Number(today.slice(8)), Number(period.to.slice(8))) : ''}
          </h2>
        )}
      </div>

      {session && !session.tenant && (
        <Alert>
          <AlertTitle>{t.noFamily.title}</AlertTitle>
          <AlertDescription>
            <Link to="/admin" className="underline underline-offset-4">
              {t.noFamily.link}
            </Link>
            {t.noFamily.after}
          </AlertDescription>
        </Alert>
      )}

      <ErrorNotice error={overview.error} />
      {overview.isPending && hasFamily && <HomeSkeleton />}

      {overview.data && overview.data.currencies.length === 0 && (
        <Alert>
          <AlertTitle>{t.noMovements.title}</AlertTitle>
          <AlertDescription>
            {overview.data.historyStart ? t.noMovements.tryAnother(overview.data.historyStart) : t.noMovements.connect}{' '}
            <Link to="/banks" className="underline underline-offset-4">
              {t.noMovements.banks}
            </Link>
          </AlertDescription>
        </Alert>
      )}

      {overview.data?.currencies.map((block: CurrencyOverview) => {
        const { currency, period: flow, pending } = block;
        const currencyFlow = moneyFlow.data?.currencies.find((c) => c.currency === currency);
        const currencyBiggest = biggest.data?.currencies.find((c) => c.currency === currency);
        const uncategorisedShare = flow.spending > 0 ? flow.uncategorisedSpending / flow.spending : 0;
        return (
          <section
            key={currency}
            className="space-y-4"
            aria-label={overview.data.currencies.length > 1 ? t.figuresIn(currency) : undefined}
          >
            {overview.data.currencies.length > 1 && <h3 className="text-lg font-medium">{currency}</h3>}
            <KpiGrid
              overview={block}
              inProgress={overview.data.inProgress}
              coverage={{ historyStart: overview.data.historyStart, accounts: overview.data.coverage }}
            />

            {currencyFlow && (
              <Card>
                <CardContent>
                  <MoneyFlow flow={currencyFlow} />
                </CardContent>
              </Card>
            )}

            <div className="space-y-1 text-sm text-muted-foreground">
              {pending.count > 0 && (
                <p>
                  {t.pendingSummary(pending.count, formatMoney(pending.net, currency))}{' '}
                  <Link
                    to={movementsLink(period, holder, { status: 'Pending' })}
                    className="underline underline-offset-4"
                  >
                    {t.seeThem}
                  </Link>
                </p>
              )}
              {uncategorisedShare >= 0.01 && (
                <p>
                  {t.uncategorisedShare(formatPercent(uncategorisedShare))}{' '}
                  <Link
                    to={movementsLink(period, holder, { uncategorised: 'true', sign: 'debit' })}
                    className="underline underline-offset-4"
                  >
                    {t.classifyIt}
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
                  <CardTitle>{t.topCategories.title}</CardTitle>
                </CardHeader>
                <CardContent>
                  <TopCategories
                    categories={block.topCategories.map((c) => ({ ...c, amount: c.spending }))}
                    total={flow.spending}
                    currency={currency}
                    colors={colors}
                    inProgress={overview.data.inProgress}
                    linkTo={exploreLink}
                    allTo={`/explore${search}`}
                  />
                </CardContent>
              </Card>
              <div className="space-y-4">
                <Card>
                  <CardHeader>
                    <CardTitle>{t.topCategories.incomeTitle}</CardTitle>
                  </CardHeader>
                  <CardContent>
                    <TopCategories
                      kind="income"
                      categories={block.topIncome.map((c) => ({ ...c, amount: c.income }))}
                      total={flow.income}
                      currency={currency}
                      colors={colors}
                      inProgress={overview.data.inProgress}
                      linkTo={(nodeId) => exploreLink(nodeId, 'income')}
                      allTo={incomeRoot}
                    />
                  </CardContent>
                </Card>
                <Card>
                  <CardHeader>
                    <CardTitle>{t.natureTitle}</CardTitle>
                  </CardHeader>
                  <CardContent>
                    <NatureSplit
                      nature={block.nature}
                      currency={currency}
                      exploreTo={(part) => {
                        const params = new URLSearchParams(search);
                        params.set('nature', part);
                        return `/explore?${params.toString()}`;
                      }}
                      movementsTo={(part) => movementsLink(period, holder, { nature: part, status: 'Booked' })}
                    />
                  </CardContent>
                </Card>
              </div>
            </div>

            {currencyBiggest && (
              <Card>
                <CardHeader>
                  <CardTitle>{t.biggest.title}</CardTitle>
                </CardHeader>
                <CardContent>
                  <BiggestMovements block={currencyBiggest} holderIsPerson={Boolean(holder) && holder !== 'joint'} />
                </CardContent>
              </Card>
            )}
          </section>
        );
      })}

      {hasFamily && <CustomCards />}

      {hasFamily && (
        <Card>
          <CardHeader>
            <CardTitle>{t.banks}</CardTitle>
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
