import { useSearchParams } from 'react-router';
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs';
import { useMarketStatus } from '@/hooks/data/market-admin';
import { useT } from '@/lib/i18n/use-t';
import { AccountsTab } from '@/pages/admin/accounts-tab';
import { FamiliesTab } from '@/pages/admin/families-tab';
import { FunnelTab } from '@/pages/admin/funnel-tab';
import { IssuesTab } from '@/pages/admin/issues-tab';
import { MarketSourcesTab } from '@/pages/admin/market-sources-tab';

const TABS = ['families', 'market', 'accounts', 'funnel', 'issues'] as const;
type TabName = (typeof TABS)[number];

const isTab = (value: string | null): value is TabName => TABS.includes(value as TabName);

/** Platform administration. One tab per area, kept in the address (`?tab=`), each with its own actions at the top. */
export function AdminPage() {
  const a = useT().admin;
  const m = useT().market.admin;
  const [params, setParams] = useSearchParams();
  const status = useMarketStatus();
  const requested = params.get('tab');
  const tab: TabName = isTab(requested) ? requested : 'families';

  return (
    <div className="space-y-4">
      <h1 className="text-2xl font-semibold tracking-tight">{a.title}</h1>
      <Tabs
        value={tab}
        onValueChange={(value) => {
          const next = new URLSearchParams(params);
          next.set('tab', value);
          setParams(next, { replace: true });
        }}
      >
        <TabsList aria-label={a.title}>
          <TabsTrigger value="families">{a.tabs.families}</TabsTrigger>
          <TabsTrigger value="market">{a.tabs.market}</TabsTrigger>
          <TabsTrigger value="accounts">{a.tabs.accounts}</TabsTrigger>
          <TabsTrigger value="funnel">{a.tabs.funnel}</TabsTrigger>
          <TabsTrigger value="issues">{m.needsDecision(status.data?.issueCount ?? 0)}</TabsTrigger>
        </TabsList>
        <TabsContent value="families">
          <FamiliesTab />
        </TabsContent>
        <TabsContent value="market">
          <MarketSourcesTab />
        </TabsContent>
        <TabsContent value="accounts">
          <AccountsTab />
        </TabsContent>
        <TabsContent value="funnel">
          <FunnelTab />
        </TabsContent>
        <TabsContent value="issues">
          <IssuesTab />
        </TabsContent>
      </Tabs>
    </div>
  );
}
