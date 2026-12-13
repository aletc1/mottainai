/**
 * Amounts are shown in the family's locale (es-ES) with the movement's own currency, never an assumed one.
 * CLDR's Spanish does not group four-digit numbers (1234,56 €); the family reads 1.234,56 €, so grouping is always on.
 */
export function formatMoney(amount: number, currency: string): string {
  try {
    return new Intl.NumberFormat('es-ES', { style: 'currency', currency, useGrouping: 'always' }).format(amount);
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
      useGrouping: 'always'
    }).format(amount);
  } catch {
    return `${Math.round(amount)} ${currency}`;
  }
}

/** `0.1234` is `12 %`. Pass a ratio, not a percentage. */
export function formatPercent(ratio: number, digits = 0): string {
  return new Intl.NumberFormat('es-ES', { style: 'percent', maximumFractionDigits: digits }).format(ratio);
}

/** A change as a signed percentage (`+4 %`, `−12 %`), so the direction never depends on a colour. */
export function formatChange(ratio: number, digits = 0): string {
  const rounded = Number(ratio.toFixed(digits + 2));
  const sign = rounded > 0 ? '+' : rounded < 0 ? '−' : '';
  return `${sign}${formatPercent(Math.abs(ratio), digits)}`;
}

const MONTHS = new Intl.DateTimeFormat('es-ES', { month: 'long', year: 'numeric', timeZone: 'UTC' });
const MONTHS_SHORT = new Intl.DateTimeFormat('es-ES', { month: 'short', timeZone: 'UTC' });

/** `2026-12` is `diciembre de 2026`. */
export function formatMonth(value: string): string {
  const [year, month] = value.split('-').map(Number);
  return MONTHS.format(new Date(Date.UTC(year, month - 1, 1)));
}

/** `2026-12` is `dic`, for chart ticks. */
export function formatMonthShort(value: string): string {
  const [year, month] = value.split('-').map(Number);
  return MONTHS_SHORT.format(new Date(Date.UTC(year, month - 1, 1))).replace('.', '');
}

/** A date-only value (`2026-11-03`) is shown as written, without a time zone shifting it. */
export function formatDate(value: string | null | undefined): string {
  if (!value) return '';
  const [year, month, day] = value.slice(0, 10).split('-').map(Number);
  return new Date(year, month - 1, day).toLocaleDateString('es-ES');
}

export function formatDateTime(value: string | null | undefined): string {
  return value ? new Date(value).toLocaleString('es-ES') : '';
}

export function formatAgo(value: string | null | undefined): string {
  if (!value) return 'never';
  const minutes = Math.max(0, Math.round((Date.now() - new Date(value).getTime()) / 60_000));
  if (minutes < 1) return 'just now';
  if (minutes < 60) return `${minutes} min ago`;
  const hours = Math.round(minutes / 60);
  if (hours < 48) return `${hours} h ago`;
  return `${Math.round(hours / 24)} d ago`;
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
