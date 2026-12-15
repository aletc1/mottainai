import type { CheckLevel, CheckLine, OrderLine } from '@/hooks/data/market';
import { getLanguage } from '@/lib/i18n/language';
import { formatPrice, formatRatio, formatSignedRatio } from '@/lib/market';

/**
 * What a sentence of the checks is written from: the level, the reason a figure is missing, the figures (with the thresholds that applied) and the labels (dates, sources, bases) of one line,
 * plus the formatters. Amounts, percentages and dates keep the es-ES style in both languages, like the rest of the app. The dictionaries take this and return the sentence.
 */
export interface CheckFacts {
  level: CheckLevel;
  reason: string | null;
  n: Record<string, number>;
  s: Record<string, string>;
  notes: string[];
  /** A fraction as `14,7 %`. */
  pct: (value: number, digits?: number) => string;
  /** A signed fraction as `+14,7 %`. */
  signed: (value: number, digits?: number) => string;
  /** A plain number with the given decimals (`4,1`). */
  num: (value: number, digits?: number) => string;
  money: (value: number, currency: string) => string;
  /** `2026-12-15` or an instant as `15/12/2026`. */
  date: (iso: string) => string;
  /** An instant as `15/12/2026, 09:30` in the zone it names. */
  moment: (iso: string, zone?: string) => string;
}

const dateOf = (iso: string) => {
  const day = iso.slice(0, 10).split('-');
  return day.length === 3 ? `${day[2]}/${day[1]}/${day[0]}` : iso;
};

export function buildFacts(line: Pick<CheckLine, 'level' | 'reason' | 'figures' | 'labels' | 'notes'>): CheckFacts {
  return {
    level: line.level,
    reason: line.reason,
    n: line.figures,
    s: line.labels,
    notes: line.notes,
    pct: (value, digits = 1) => formatRatio(value, digits),
    signed: (value, digits = 1) => formatSignedRatio(value, digits),
    num: (value, digits = 1) =>
      new Intl.NumberFormat('es-ES', { minimumFractionDigits: digits, maximumFractionDigits: digits }).format(value),
    money: formatPrice,
    date: dateOf,
    moment: (iso, zone) => {
      try {
        return new Intl.DateTimeFormat(getLanguage() === 'es' ? 'es-ES' : 'en-GB', {
          day: '2-digit',
          month: '2-digit',
          year: 'numeric',
          hour: '2-digit',
          minute: '2-digit',
          timeZone: zone
        }).format(new Date(iso));
      } catch {
        return dateOf(iso);
      }
    }
  };
}

export function buildOrderFacts(line: OrderLine): CheckFacts {
  return buildFacts({ level: line.level, reason: null, figures: line.figures, labels: line.labels, notes: [] });
}
