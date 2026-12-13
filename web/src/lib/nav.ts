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

export interface NavItem {
  to: string;
  label: string;
  icon: LucideIcon;
  /** The link keeps the period and holder of the dashboard (`?p=&h=`). */
  carriesFilters?: boolean;
}

export interface NavGroup {
  label: string;
  items: NavItem[];
}

/** The sidebar, grouped by what a person is doing. Items a person may not use are left out. */
export function navGroups(session: Session | null | undefined): NavGroup[] {
  return [
    {
      label: 'Overview',
      items: [
        { to: '/', label: 'Home', icon: Home, carriesFilters: true },
        { to: '/explore', label: 'Explore', icon: BarChart3, carriesFilters: true }
      ]
    },
    {
      label: 'Money',
      items: [
        { to: '/accounts', label: 'Accounts', icon: Wallet },
        { to: '/transactions', label: 'Transactions', icon: ReceiptText }
      ]
    },
    {
      label: 'Investing',
      items: [{ to: '/market', label: 'Mercado', icon: TrendingUp }]
    },
    {
      label: 'Classification',
      items: [
        { to: '/categories', label: 'Categories', icon: FolderTree },
        { to: '/tags', label: 'Tags', icon: Tags },
        { to: '/rules', label: 'Rules', icon: Wand2 },
        { to: '/change-sets', label: 'Change history', icon: History }
      ]
    },
    {
      label: 'Banks',
      items: [
        { to: '/banks', label: 'Banks', icon: Landmark },
        { to: '/connectors', label: 'Connectors', icon: KeyRound }
      ]
    },
    {
      label: 'Family',
      items: [
        ...(session?.role === 'Owner' ? [{ to: '/members', label: 'Members', icon: Users }] : []),
        { to: '/account', label: 'Account', icon: UserCog },
        ...(session?.platformAdmin ? [{ to: '/admin', label: 'Administration', icon: Building2 }] : [])
      ]
    }
  ];
}

/** The four places a thumb reaches most; everything else is under "More". */
export const tabPaths = ['/', '/explore', '/transactions', '/accounts'] as const;
