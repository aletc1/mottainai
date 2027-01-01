import { createBrowserRouter } from 'react-router';
import { RequireAuth, RequireOwner, RequirePlatformAdmin } from '@/components/route-guards';
import { AppShell } from '@/layouts/app-shell';
import { LegalLayout } from '@/layouts/legal-layout';
import { PublicLayout } from '@/layouts/public-layout';
import { AccountPage } from '@/pages/account/account-page';
import { AccountsPage } from '@/pages/accounts/accounts-page';
import { AdminPage } from '@/pages/admin/admin-page';
import { BanksPage } from '@/pages/banks/banks-page';
import { CardPage } from '@/pages/cards/card-page';
import { ConnectionPage } from '@/pages/banks/connection-page';
import { ConnectPage } from '@/pages/banks/connect-page';
import { FinishPage } from '@/pages/banks/finish-page';
import { ChangeSetPage, ChangeSetsPage } from '@/pages/change-sets/change-sets-page';
import { ConnectorWizard } from '@/pages/connectors/connector-wizard';
import { ConnectorsPage } from '@/pages/connectors/connectors-page';
import { InvitePage } from '@/pages/invite/invite-page';
import { PrivacyPage } from '@/pages/legal/privacy-page';
import { TermsPage } from '@/pages/legal/terms-page';
import { LoginPage } from '@/pages/login/login-page';
import { ConsentPage } from '@/pages/mcp/consent-page';
import { MembersPage } from '@/pages/members/members-page';
import { NotFoundPage } from '@/pages/not-found/not-found-page';
import { RuleEditorPage } from '@/pages/rules/rule-editor-page';
import { RulesPage } from '@/pages/rules/rules-page';
import { TreesPage } from '@/pages/trees/trees-page';
import { TransactionsPage } from '@/pages/transactions/transactions-page';

export const router = createBrowserRouter([
  {
    // Reachable without signing in.
    element: <PublicLayout />,
    children: [
      { path: '/login', element: <LoginPage /> },
      { path: '/invite', element: <InvitePage /> },
      // The bank redirect that arrived with no session lands here with the code in the fragment; the page signs the person in first, so it cannot sit behind the guard.
      { path: '/banks/finish', element: <FinishPage /> }
    ]
  },
  {
    // Public on purpose: the privacy notice and the terms must be readable by anyone (the bank connection provider asks for their URLs).
    element: <LegalLayout />,
    children: [
      { path: '/privacy', element: <PrivacyPage /> },
      { path: '/terms', element: <TermsPage /> }
    ]
  },
  {
    // The consent screen of an application that asks to connect (MCP, S9): it needs a session, but it is a page of its own and not part of the app shell.
    element: <RequireAuth />,
    children: [{ element: <PublicLayout />, children: [{ path: '/consent', element: <ConsentPage /> }] }]
  },
  {
    // Everything else needs a session; later sessions add their pages here.
    element: <RequireAuth />,
    children: [
      {
        element: <AppShell />,
        children: [
          {
            // The pages with charts load on demand: the charting library is most of the bundle.
            index: true,
            lazy: async () => ({ Component: (await import('@/pages/home/home-page')).HomePage }),
            handle: { filters: true }
          },
          {
            path: '/explore',
            lazy: async () => ({ Component: (await import('@/pages/explore/explore-page')).ExplorePage }),
            handle: { filters: true }
          },
          {
            // Market data (INV-1): global reference data, not the family's. The pages load on demand with their charts.
            path: '/market',
            lazy: async () => ({ Component: (await import('@/pages/market/explorer-page')).ExplorerPage })
          },
          {
            // The weekly lists "En el foco" (INV-8). A static segment wins over `:key`, and `focus` is not a key of any instrument.
            path: '/market/focus',
            lazy: async () => ({ Component: (await import('@/pages/market/focus/focus-page')).FocusPage })
          },
          {
            path: '/market/:key',
            lazy: async () => ({ Component: (await import('@/pages/market/asset-page')).AssetPage })
          },
          { path: '/connectors', element: <ConnectorsPage /> },
          { path: '/connectors/new', element: <ConnectorWizard /> },
          { path: '/banks', element: <BanksPage /> },
          { path: '/banks/connect', element: <ConnectPage /> },
          { path: '/banks/:id', element: <ConnectionPage /> },
          { path: '/accounts', element: <AccountsPage /> },
          { path: '/cards/:id', element: <CardPage /> },
          { path: '/transactions', element: <TransactionsPage /> },
          { path: '/categories', element: <TreesPage kind="categories" /> },
          {
            path: '/categories/:id',
            lazy: async () => {
              const { NodePage } = await import('@/pages/trees/node-page');
              return { Component: () => <NodePage kind="categories" /> };
            },
            handle: { filters: true }
          },
          { path: '/tags', element: <TreesPage kind="tags" /> },
          {
            path: '/tags/:id',
            lazy: async () => {
              const { NodePage } = await import('@/pages/trees/node-page');
              return { Component: () => <NodePage kind="tags" /> };
            },
            handle: { filters: true }
          },
          { path: '/rules', element: <RulesPage /> },
          { path: '/rules/:id', element: <RuleEditorPage /> },
          { path: '/change-sets', element: <ChangeSetsPage /> },
          { path: '/change-sets/:id', element: <ChangeSetPage /> },
          { path: '/account', element: <AccountPage /> },
          { element: <RequireOwner />, children: [{ path: '/members', element: <MembersPage /> }] },
          { element: <RequirePlatformAdmin />, children: [{ path: '/admin', element: <AdminPage /> }] },
          { path: '*', element: <NotFoundPage /> }
        ]
      }
    ]
  }
]);
