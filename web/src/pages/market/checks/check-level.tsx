import { CircleHelp, CircleCheck, Info, OctagonX, TriangleAlert, type LucideIcon } from 'lucide-react';
import type { CheckLevel } from '@/hooks/data/market';
import { useT } from '@/lib/i18n/use-t';

const STYLES: Record<CheckLevel, { icon: LucideIcon; className: string }> = {
  Ok: { icon: CircleCheck, className: 'text-emerald-700 dark:text-emerald-400' },
  Warn: { icon: TriangleAlert, className: 'text-amber-700 dark:text-amber-400' },
  Alert: { icon: OctagonX, className: 'text-destructive' },
  Info: { icon: Info, className: 'text-muted-foreground' },
  NoData: { icon: CircleHelp, className: 'text-muted-foreground' },
  NotApplicable: { icon: Info, className: 'text-muted-foreground' }
};

/** The mark of a level: an icon and its word for a screen reader, so the colour is never the only cue. */
export function CheckLevelMark({ level }: { level: CheckLevel }) {
  const t = useT().market.checks;
  const { icon: Icon, className } = STYLES[level];
  return (
    <span className={`mt-0.5 shrink-0 ${className}`}>
      <Icon className="size-4" aria-hidden="true" />
      <span className="sr-only">{t.levels[level]}</span>
    </span>
  );
}
