import { CircleHelp, CircleCheck, Info, OctagonX, TriangleAlert, type LucideIcon } from 'lucide-react';
import type { CheckLevel } from '@/hooks/data/market';

/** The icon and the colour of each check level: the only colours the market lists use. */
export const STYLES: Record<CheckLevel, { icon: LucideIcon; className: string }> = {
  Ok: { icon: CircleCheck, className: 'text-emerald-700 dark:text-emerald-400' },
  Warn: { icon: TriangleAlert, className: 'text-amber-700 dark:text-amber-400' },
  Alert: { icon: OctagonX, className: 'text-destructive' },
  Info: { icon: Info, className: 'text-muted-foreground' },
  NoData: { icon: CircleHelp, className: 'text-muted-foreground' },
  NotApplicable: { icon: Info, className: 'text-muted-foreground' }
};
