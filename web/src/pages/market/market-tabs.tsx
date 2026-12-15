import { NavLink } from 'react-router';
import { useT } from '@/lib/i18n/use-t';
import { cn } from '@/lib/utils';

/** The two sections of the market area: the explorer and the weekly lists. */
export function MarketTabs() {
  const t = useT().market.focus.tabs;
  const tabs = [
    { to: '/market', label: t.explore, end: true },
    { to: '/market/focus', label: t.focus, end: false }
  ];
  return (
    <nav aria-label={t.label} className="flex gap-1 border-b">
      {tabs.map((tab) => (
        <NavLink
          key={tab.to}
          to={tab.to}
          end={tab.end}
          className={({ isActive }) =>
            cn(
              '-mb-px border-b-2 px-3 py-2 text-sm font-medium transition-colors focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none',
              isActive
                ? 'border-foreground text-foreground'
                : 'border-transparent text-muted-foreground hover:text-foreground'
            )
          }
        >
          {tab.label}
        </NavLink>
      ))}
    </nav>
  );
}
