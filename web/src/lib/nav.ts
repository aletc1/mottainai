import {
  BarChart3,
  Building2,
  FolderTree,
  History,
  Home,
  KeyRound,
  Landmark,
  ReceiptText,
  TrendingUp,
  Tags,
  UserCog,
  Users,
  Wallet,
  Wand2,
  type LucideIcon
} from 'lucide-react';
import type { Session } from '@/hooks/data/session';
import type { Messages } from '@/lib/i18n/messages';

export interface NavItem {
  to: string;
  label: string;
  icon: LucideIcon;
  /** The link keeps the period and holder of the dashboard (`?p=&h=`). */
  carriesFilters?: boolean;
}

export interface NavGroup {
  /** Stable, for React keys: the label changes with the language. */
  id: string;
  label: string;
  items: NavItem[];
}

/** The sidebar, grouped by what a person is doing. Items a person may not use are left out. */
export function navGroups(session: Session | null | undefined, t: Messages): NavGroup[] {
  const label = t.nav.items;
  return [
    {
      id: 'overview',
      label: t.nav.groups.overview,
      items: [
        { to: '/', label: label.home, icon: Home, carriesFilters: true },
        { to: '/explore', label: label.explore, icon: BarChart3, carriesFilters: true }
      ]
    },
    {
      id: 'money',
      label: t.nav.groups.money,
      items: [
        { to: '/accounts', label: label.accounts, icon: Wallet },
        { to: '/transactions', label: label.transactions, icon: ReceiptText }
      ]
    },
    {
      id: 'investing',
      label: t.nav.groups.investing,
      items: [{ to: '/market', label: label.market, icon: TrendingUp }]
    },
    {
      id: 'classification',
      label: t.nav.groups.classification,
      items: [
        { to: '/categories', label: label.categories, icon: FolderTree },
        { to: '/tags', label: label.tags, icon: Tags },
        { to: '/rules', label: label.rules, icon: Wand2 },
        { to: '/change-sets', label: label.changeSets, icon: History }
      ]
    },
    {
      id: 'banks',
      label: t.nav.groups.banks,
      items: [
        { to: '/banks', label: label.banks, icon: Landmark },
        { to: '/connectors', label: label.connectors, icon: KeyRound }
      ]
    },
    {
      id: 'family',
      label: t.nav.groups.family,
      items: [
        ...(session?.role === 'Owner' ? [{ to: '/members', label: label.members, icon: Users }] : []),
        { to: '/account', label: label.account, icon: UserCog },
        ...(session?.platformAdmin ? [{ to: '/admin', label: label.admin, icon: Building2 }] : [])
      ]
    }
  ];
}

/** The four places a thumb reaches most; everything else is under "More". */
export const tabPaths = ['/', '/explore', '/transactions', '/accounts'] as const;
