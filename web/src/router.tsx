import { createBrowserRouter } from 'react-router';
import { RequireAuth, RequireOwner, RequirePlatformAdmin } from '@/components/route-guards';
import { AppShell } from '@/layouts/app-shell';
import { PublicLayout } from '@/layouts/public-layout';
import { AccountPage } from '@/pages/account/account-page';
import { AdminPage } from '@/pages/admin/admin-page';
import { HomePage } from '@/pages/home/home-page';
import { InvitePage } from '@/pages/invite/invite-page';
import { LoginPage } from '@/pages/login/login-page';
import { MembersPage } from '@/pages/members/members-page';
import { NotFoundPage } from '@/pages/not-found/not-found-page';

export const router = createBrowserRouter([
  {
    // Reachable without signing in.
    element: <PublicLayout />,
    children: [
      { path: '/login', element: <LoginPage /> },
      { path: '/invite', element: <InvitePage /> }
    ]
  },
  {
    // Everything else needs a session; later sessions add their pages here.
    element: <RequireAuth />,
    children: [
      {
        element: <AppShell />,
        children: [
          { index: true, element: <HomePage /> },
          { path: '/account', element: <AccountPage /> },
          { element: <RequireOwner />, children: [{ path: '/members', element: <MembersPage /> }] },
          { element: <RequirePlatformAdmin />, children: [{ path: '/admin', element: <AdminPage /> }] },
          { path: '*', element: <NotFoundPage /> }
        ]
      }
    ]
  }
]);
