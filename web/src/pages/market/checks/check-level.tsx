import type { CheckLevel } from '@/hooks/data/market';
import { useT } from '@/lib/i18n/use-t';
import { STYLES } from '@/pages/market/checks/check-level-styles';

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
