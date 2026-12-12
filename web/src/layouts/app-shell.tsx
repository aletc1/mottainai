import {
  Building2,
  CalendarRange,
  FolderTree,
  History,
  Home,
  KeyRound,
  Landmark,
  LogOut,
  ReceiptText,
  Tags,
  UserCog,
  Users,
  Wand2,
  Wallet,
  type LucideIcon
} from 'lucide-react';
import { NavLink, Outlet } from 'react-router';
import { AttentionBanner } from '@/components/attention-banner';
import { LegalLinks } from '@/components/legal-links';
import { Button } from '@/components/ui/button';
import { useLogout, useSession } from '@/hooks/data/session';
import { cn } from '@/lib/utils';

interface NavItem {
  to: string;
  label: string;
  icon: LucideIcon;
  show: boolean;
}

/**
 * The frame of every signed-in page: a sidebar (a strip on phones), a header with the period selector the dashboards of later sessions will use, and the
 * person's menu. Later sessions only add pages and navigation items.
 */
export function AppShell() {
  const { data: session } = useSession();
  const logout = useLogout();

  const items: NavItem[] = [
    { to: '/', label: 'Home', icon: Home, show: true },
    { to: '/accounts', label: 'Accounts', icon: Wallet, show: true },
    { to: '/transactions', label: 'Transactions', icon: ReceiptText, show: true },
    { to: '/categories', label: 'Categories', icon: FolderTree, show: true },
    { to: '/tags', label: 'Tags', icon: Tags, show: true },
    { to: '/rules', label: 'Rules', icon: Wand2, show: true },
    { to: '/change-sets', label: 'Change history', icon: History, show: true },
    { to: '/banks', label: 'Banks', icon: Landmark, show: true },
    { to: '/connectors', label: 'Connectors', icon: KeyRound, show: true },
    { to: '/members', label: 'Members', icon: Users, show: session?.role === 'Owner' },
    { to: '/account', label: 'Account', icon: UserCog, show: true },
    { to: '/admin', label: 'Administration', icon: Building2, show: session?.platformAdmin === true }
  ];
  const visible = items.filter((item) => item.show);

  const link = ({ isActive }: { isActive: boolean }) =>
    cn(
      'flex items-center gap-2 rounded-lg px-3 py-2 text-sm font-medium whitespace-nowrap transition-colors hover:bg-muted',
      isActive ? 'bg-muted text-foreground' : 'text-muted-foreground'
    );

  return (
    <div className="min-h-svh bg-background text-foreground md:grid md:grid-cols-[14rem_1fr]">
      <aside className="hidden flex-col gap-1 border-r p-3 md:flex">
        <p className="px-3 py-2 text-lg font-semibold tracking-tight">Mottainai</p>
        <nav className="flex flex-col gap-1" aria-label="Main">
          {visible.map(({ to, label, icon: Icon }) => (
            <NavLink key={to} to={to} end={to === '/'} className={link}>
              <Icon className="size-4" />
              {label}
            </NavLink>
          ))}
        </nav>
      </aside>

      <div className="flex min-w-0 flex-col">
        <header className="flex flex-wrap items-center gap-3 border-b px-4 py-2">
          <p className="text-lg font-semibold tracking-tight md:hidden">Mottainai</p>
          <p className="hidden truncate text-sm text-muted-foreground md:block">
            {session?.tenant?.name ?? 'No family yet'}
          </p>

          <div className="ml-auto flex items-center gap-3">
            {/* Placeholder: the dashboards of S10 will drive this. */}
            <label className="flex items-center gap-2 text-sm text-muted-foreground">
              <CalendarRange className="size-4" aria-hidden="true" />
              <span className="sr-only">Period</span>
              <select
                disabled
                title="Available when the dashboard arrives"
                className="h-8 rounded-lg border bg-background px-2 text-sm opacity-60"
                defaultValue="month"
              >
                <option value="month">This month</option>
              </select>
            </label>
            <span className="hidden max-w-40 truncate text-sm sm:block">
              {session?.user.displayName ?? session?.user.email ?? ''}
            </span>
            <Button variant="outline" size="sm" onClick={() => logout.mutate()} disabled={logout.isPending}>
              <LogOut />
              Sign out
            </Button>
          </div>
          <nav className="-mx-1 flex w-full gap-1 overflow-x-auto md:hidden" aria-label="Main (mobile)">
            {visible.map(({ to, label, icon: Icon }) => (
              <NavLink key={to} to={to} end={to === '/'} className={link}>
                <Icon className="size-4" />
                {label}
              </NavLink>
            ))}
          </nav>
        </header>

        <AttentionBanner />
        <main className="mx-auto w-full max-w-4xl flex-1 px-4 py-6">
          <Outlet />
        </main>
        <footer className="px-4 py-4 text-xs text-muted-foreground">
          <LegalLinks />
        </footer>
      </div>
    </div>
  );
}
