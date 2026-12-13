import { Ellipsis, LogOut } from 'lucide-react';
import { useState } from 'react';
import { NavLink, Outlet, useLocation, useMatches } from 'react-router';
import { AttentionBanner } from '@/components/attention-banner';
import { FiltersBar } from '@/components/dashboard/filters-bar';
import { InstallPrompt } from '@/components/install-prompt';
import { LegalLinks } from '@/components/legal-links';
import { OfflineBanner } from '@/components/offline-banner';
import { Modal } from '@/components/modal';
import { LanguageSwitcher } from '@/components/language-switcher';
import { Button } from '@/components/ui/button';
import { useDashboardFilters } from '@/hooks/use-dashboard-filters';
import { useLogout, useSession } from '@/hooks/data/session';
import { useT } from '@/lib/i18n/use-t';
import { navGroups, tabPaths, type NavItem } from '@/lib/nav';
import { cn } from '@/lib/utils';

/** A route sets `handle: { filters: true }` to show the period and holder controls. */
function useShowsFilters() {
  return useMatches().some((match) => (match.handle as { filters?: boolean } | undefined)?.filters === true);
}

/**
 * The frame of every signed-in page: a grouped sidebar on wide screens, a bottom tab bar on phones (the thumb's reach), a header with the dashboard's
 * period and holder controls where they apply, and the person's menu. Later sessions only add pages and navigation items.
 */
export function AppShell() {
  const { data: session } = useSession();
  const t = useT();
  const logout = useLogout();
  const showsFilters = useShowsFilters();
  const { search } = useDashboardFilters();
  const [more, setMore] = useState(false);
  const location = useLocation();

  const groups = navGroups(session, t);
  const all = groups.flatMap((group) => group.items);
  const tabs = tabPaths.map((path) => all.find((item) => item.to === path)).filter((item): item is NavItem => !!item);
  const others = groups
    .map((group) => ({ ...group, items: group.items.filter((item) => !tabPaths.some((path) => path === item.to)) }))
    .filter((group) => group.items.length > 0);
  const moreIsActive = others.some((group) =>
    group.items.some((item) => location.pathname === item.to || location.pathname.startsWith(`${item.to}/`))
  );

  const target = (item: NavItem) => ({ pathname: item.to, search: item.carriesFilters ? search : '' });
  const link = ({ isActive }: { isActive: boolean }) =>
    cn(
      'flex items-center gap-2 rounded-lg px-3 py-2 text-sm font-medium whitespace-nowrap transition-colors hover:bg-muted',
      isActive ? 'bg-muted text-foreground' : 'text-muted-foreground'
    );
  const tab = ({ isActive }: { isActive: boolean }) =>
    cn(
      'flex min-h-14 flex-1 flex-col items-center justify-center gap-0.5 px-1 text-xs font-medium',
      isActive ? 'text-foreground' : 'text-muted-foreground'
    );

  return (
    <div className="min-h-svh bg-background text-foreground md:grid md:grid-cols-[14rem_1fr]">
      <aside className="hidden flex-col gap-3 overflow-y-auto border-r p-3 md:flex">
        <div className="flex items-center gap-1 px-1">
          <LanguageSwitcher />
          <p className="px-2 py-2 text-lg font-semibold tracking-tight">{t.nav.brand}</p>
        </div>
        <nav className="flex flex-col gap-3" aria-label={t.nav.main}>
          {groups.map((group) => (
            <div key={group.id} className="flex flex-col gap-1">
              <p className="px-3 text-xs font-medium tracking-wide text-muted-foreground uppercase">{group.label}</p>
              {group.items.map((item) => (
                <NavLink key={item.to} to={target(item)} end={item.to === '/'} className={link}>
                  <item.icon className="size-4" aria-hidden="true" />
                  {item.label}
                </NavLink>
              ))}
            </div>
          ))}
        </nav>
      </aside>

      <div className="flex min-w-0 flex-col pb-16 md:pb-0">
        <header className="flex flex-wrap items-center gap-x-4 gap-y-2 border-b px-4 py-2">
          <div className="flex items-center gap-1 md:hidden">
            <LanguageSwitcher />
            <p className="text-lg font-semibold tracking-tight">{t.nav.brand}</p>
          </div>
          <p className="hidden truncate text-sm text-muted-foreground md:block">
            {session?.tenant?.name ?? t.nav.noFamilyYet}
          </p>
          {showsFilters && (
            <div className="order-last w-full md:order-none md:w-auto">
              <FiltersBar />
            </div>
          )}
          <div className="ml-auto flex items-center gap-3">
            <span className="hidden max-w-40 truncate text-sm md:block">
              {session?.user.displayName ?? session?.user.email ?? ''}
            </span>
            <Button
              variant="outline"
              size="sm"
              className="hidden md:inline-flex"
              onClick={() => logout.mutate()}
              disabled={logout.isPending}
            >
              <LogOut />
              {t.nav.signOut}
            </Button>
          </div>
        </header>

        <OfflineBanner />
        <AttentionBanner />
        <main className="mx-auto w-full max-w-6xl flex-1 px-4 py-6">
          <Outlet />
        </main>
        <footer className="px-4 py-4 text-xs text-muted-foreground">
          <LegalLinks />
        </footer>
      </div>

      <nav
        aria-label={t.nav.mainMobile}
        className="fixed inset-x-0 bottom-0 z-40 flex border-t bg-background pb-[env(safe-area-inset-bottom)] md:hidden"
      >
        {tabs.map((item) => (
          <NavLink key={item.to} to={target(item)} end={item.to === '/'} className={tab}>
            <item.icon className="size-5" aria-hidden="true" />
            {item.label}
          </NavLink>
        ))}
        <button
          type="button"
          onClick={() => setMore(true)}
          aria-haspopup="dialog"
          className={tab({ isActive: moreIsActive })}
        >
          <Ellipsis className="size-5" aria-hidden="true" />
          {t.nav.more}
        </button>
      </nav>

      {more && (
        <Modal title={t.nav.more} onClose={() => setMore(false)}>
          <nav className="space-y-4" aria-label={t.nav.more}>
            {others.map((group) => (
              <div key={group.id} className="flex flex-col gap-1">
                <p className="px-3 text-xs font-medium tracking-wide text-muted-foreground uppercase">{group.label}</p>
                {group.items.map((item) => (
                  <NavLink key={item.to} to={target(item)} className={link} onClick={() => setMore(false)}>
                    <item.icon className="size-4" aria-hidden="true" />
                    {item.label}
                  </NavLink>
                ))}
              </div>
            ))}
          </nav>
          <InstallPrompt />
          <Button variant="outline" onClick={() => logout.mutate()} disabled={logout.isPending}>
            <LogOut />
            {t.nav.signOut}
          </Button>
        </Modal>
      )}
    </div>
  );
}
