import { getLanguage, type Language } from '@/lib/i18n/language';
import { messages } from '@/lib/i18n/messages';

/**
 * Amounts are shown in the family's locale (es-ES) with the movement's own currency, never an assumed one.
 * CLDR's Spanish does not group four-digit numbers (1234,56 €); the family reads 1.234,56 €, so grouping is always on. `signDisplay: 'negative'` keeps
 * a sum that is nothing (or rounds to nothing) from reading `-0,00 €`.
 */
export function formatMoney(amount: number, currency: string): string {
  try {
    return new Intl.NumberFormat('es-ES', {
      style: 'currency',
      currency,
      useGrouping: 'always',
      signDisplay: 'negative'
    }).format(amount);
  } catch {
    return `${new Intl.NumberFormat('es-ES', { minimumFractionDigits: 2, useGrouping: 'always' }).format(amount)} ${currency}`;
  }
}

/** Whole units, for chart axes and tight spaces: `1.235 €`. */
export function formatMoneyShort(amount: number, currency: string): string {
  try {
    return new Intl.NumberFormat('es-ES', {
      style: 'currency',
      currency,
      maximumFractionDigits: 0,
      useGrouping: 'always',
      signDisplay: 'negative'
    }).format(amount);
  } catch {
    return `${Math.round(amount)} ${currency}`;
  }
}

/** `0.1234` is `12 %`. Pass a ratio, not a percentage. */
/**
 * The text colour of an amount: the app's red for money out and green for money in, none for zero. The figure always carries its own sign too, so the colour is never the only way to tell them apart.
 */
export function amountTone(amount: number): string {
  // Judged on the cents, so an amount shown as 0,00 is never red or green.
  const cents = Math.round(amount * 100);
  if (cents < 0) return 'text-destructive';
  if (cents > 0) return 'text-emerald-700 dark:text-emerald-400';
  return '';
}

export function formatPercent(ratio: number, digits = 0): string {
  return new Intl.NumberFormat('es-ES', { style: 'percent', maximumFractionDigits: digits }).format(ratio);
}

/** A change as a signed percentage (`+4 %`, `−12 %`), so the direction never depends on a colour. */
export function formatChange(ratio: number, digits = 0): string {
  const rounded = Number(ratio.toFixed(digits + 2));
  const sign = rounded > 0 ? '+' : rounded < 0 ? '−' : '';
  return `${sign}${formatPercent(Math.abs(ratio), digits)}`;
}

/**
 * Numbers, amounts and dd/mm/yyyy dates are the family's (es-ES) in both languages; only the words (month names, "ago") follow the language of the screen.
 * The formatters are made per language and kept, because building an `Intl` formatter is not cheap.
 */
const WORD_LOCALE: Record<Language, string> = { en: 'en-GB', es: 'es-ES' };
const monthFormats = new Map<string, Intl.DateTimeFormat>();

function monthFormat(language: Language, style: 'long' | 'short'): Intl.DateTimeFormat {
  const key = `${language}/${style}`;
  let format = monthFormats.get(key);
  if (!format) {
    format = new Intl.DateTimeFormat(
      WORD_LOCALE[language],
      style === 'long' ? { month: 'long', year: 'numeric', timeZone: 'UTC' } : { month: 'short', timeZone: 'UTC' }
    );
    monthFormats.set(key, format);
  }
  return format;
}

/** `2026-12` is `diciembre de 2026` (es) or `December 2026` (en). */
export function formatMonth(value: string, language: Language = getLanguage()): string {
  const [year, month] = value.split('-').map(Number);
  return monthFormat(language, 'long').format(new Date(Date.UTC(year, month - 1, 1)));
}

/** `2026-12` is `dic` or `Dec`, for chart ticks. */
export function formatMonthShort(value: string, language: Language = getLanguage()): string {
  const [year, month] = value.split('-').map(Number);
  return monthFormat(language, 'short')
    .format(new Date(Date.UTC(year, month - 1, 1)))
    .replace('.', '');
}

/** A date-only value (`2026-11-03`) is shown as written, without a time zone shifting it. */
export function formatDate(value: string | null | undefined): string {
  if (!value) return '';
  const [year, month, day] = value.slice(0, 10).split('-').map(Number);
  return new Date(year, month - 1, day).toLocaleDateString('es-ES');
}

/** The calendar day of a timestamp, in the viewer's own time zone (`3/11/2026`). */
export function formatDay(value: string | null | undefined): string {
  return value ? new Date(value).toLocaleDateString('es-ES') : '';
}

/** The hour and minutes of a timestamp (`09:05`). */
export function formatTime(value: string | null | undefined): string {
  return value ? new Date(value).toLocaleTimeString('es-ES', { hour: '2-digit', minute: '2-digit' }) : '';
}

export function formatDateTime(value: string | null | undefined): string {
  return value ? new Date(value).toLocaleString('es-ES') : '';
}

export function formatAgo(value: string | null | undefined, language: Language = getLanguage()): string {
  const ago = messages[language].common.ago;
  if (!value) return ago.never;
  const minutes = Math.max(0, Math.round((Date.now() - new Date(value).getTime()) / 60_000));
  if (minutes < 1) return ago.justNow;
  if (minutes < 60) return ago.minutes(minutes);
  const hours = Math.round(minutes / 60);
  if (hours < 48) return ago.hours(hours);
  return ago.days(Math.round(hours / 24));
}

/**
 * The tick labels of a money axis: whole numbers in full while the axis stays under 10.000, compact (`20 mil`) once it reaches it, one style for the whole axis.
 * The currency is in the chart's title and table, not on every tick, so the labels never run out of room.
 */
export function axisFormatter(values: number[]): (value: number) => string {
  const top = Math.max(0, ...values.map((v) => Math.abs(v)));
  const format =
    top >= 10_000
      ? new Intl.NumberFormat('es-ES', { notation: 'compact', maximumFractionDigits: 1 })
      : new Intl.NumberFormat('es-ES', { maximumFractionDigits: 0, useGrouping: 'always' });
  return (value) => format.format(value);
}
