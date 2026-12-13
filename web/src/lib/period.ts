/**
 * The period every dashboard view is about, kept in the address (`?p=`) so a view can be shared:
 * `2026-12` (month), `2026-Q4` (quarter), `2026` (year) or `2026-01-05..2026-02-10` (custom). Dates are
 * date-only strings (`yyyy-mm-dd`); the arithmetic is on the calendar, never on instants, so no time zone shifts a day.
 */
import { formatDate, formatMonth } from '@/lib/format';
import { currentMessages } from '@/lib/i18n/use-t';

export type PeriodKind = 'month' | 'quarter' | 'year' | 'custom';

export interface Period {
  kind: PeriodKind;
  /** What goes in the address. */
  key: string;
  from: string;
  to: string;
  /** In the language of the moment it was made: whoever keeps a period around must make it again when the language changes. */
  label: string;
}

const pad = (n: number, width = 2) => String(n).padStart(width, '0');
const iso = (date: Date) => `${pad(date.getUTCFullYear(), 4)}-${pad(date.getUTCMonth() + 1)}-${pad(date.getUTCDate())}`;
const utc = (year: number, month: number, day: number) => new Date(Date.UTC(year, month - 1, day));

function parseDate(value: string): Date | null {
  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value);
  if (!match) return null;
  const [year, month, day] = [Number(match[1]), Number(match[2]), Number(match[3])];
  const date = utc(year, month, day);
  return iso(date) === value ? date : null;
}

const lastDayOfMonth = (year: number, month: number) => iso(utc(year, month + 1, 0));

export function monthPeriod(year: number, month: number): Period {
  const key = `${pad(year, 4)}-${pad(month)}`;
  return { kind: 'month', key, from: `${key}-01`, to: lastDayOfMonth(year, month), label: formatMonth(key) };
}

export function quarterPeriod(year: number, quarter: number): Period {
  const first = (quarter - 1) * 3 + 1;
  return {
    kind: 'quarter',
    key: `${pad(year, 4)}-Q${quarter}`,
    from: `${pad(year, 4)}-${pad(first)}-01`,
    to: lastDayOfMonth(year, first + 2),
    label: currentMessages().dashboard.period.quarterLabel(quarter, year)
  };
}

export function yearPeriod(year: number): Period {
  return {
    kind: 'year',
    key: pad(year, 4),
    from: `${pad(year, 4)}-01-01`,
    to: `${pad(year, 4)}-12-31`,
    label: String(year)
  };
}

export function customPeriod(from: string, to: string): Period {
  return { kind: 'custom', key: `${from}..${to}`, from, to, label: `${formatDate(from)} – ${formatDate(to)}` };
}

/** The period of a kind that contains `today` (a `yyyy-mm-dd`). A custom one starts as the current month. */
export function currentPeriod(kind: PeriodKind, today: string): Period {
  const [year, month] = today.split('-').map(Number);
  switch (kind) {
    case 'quarter':
      return quarterPeriod(year, Math.ceil(month / 3));
    case 'year':
      return yearPeriod(year);
    case 'custom': {
      const m = monthPeriod(year, month);
      return customPeriod(m.from, m.to);
    }
    default:
      return monthPeriod(year, month);
  }
}

/** An address value, or the current month when it is missing or malformed: a bad link never breaks the page. */
export function parsePeriod(key: string | null | undefined, today: string): Period {
  const value = key?.trim() ?? '';
  let match = /^((?:19|20)\d{2})-(0[1-9]|1[0-2])$/.exec(value);
  if (match) return monthPeriod(Number(match[1]), Number(match[2]));
  match = /^((?:19|20)\d{2})-Q([1-4])$/.exec(value);
  if (match) return quarterPeriod(Number(match[1]), Number(match[2]));
  match = /^((?:19|20)\d{2})$/.exec(value);
  if (match) return yearPeriod(Number(match[1]));
  match = /^((?:19|20)\d{2}-\d{2}-\d{2})\.\.((?:19|20)\d{2}-\d{2}-\d{2})$/.exec(value);
  if (match && parseDate(match[1]) && parseDate(match[2]) && match[1] <= match[2])
    return customPeriod(match[1], match[2]);
  return currentPeriod('month', today);
}

/** The period `delta` steps away (months, quarters, years; a custom one moves by its own length). */
export function shiftPeriod(period: Period, delta: number): Period {
  const [year, month] = period.from.split('-').map(Number);
  switch (period.kind) {
    case 'month': {
      const index = year * 12 + (month - 1) + delta;
      return monthPeriod(Math.floor(index / 12), (index % 12) + 1);
    }
    case 'quarter': {
      const index = year * 4 + (month - 1) / 3 + delta;
      return quarterPeriod(Math.floor(index / 4), (index % 4) + 1);
    }
    case 'year':
      return yearPeriod(year + delta);
    default: {
      const days = daysBetween(period.from, period.to) + 1;
      return customPeriod(addDays(period.from, delta * days), addDays(period.to, delta * days));
    }
  }
}

export function addDays(value: string, days: number): string {
  const date = parseDate(value)!;
  date.setUTCDate(date.getUTCDate() + days);
  return iso(date);
}

export function daysBetween(from: string, to: string): number {
  return Math.round((parseDate(to)!.getTime() - parseDate(from)!.getTime()) / 86_400_000);
}

/** The same calendar dates one year earlier; 29 February becomes 28 February. */
export function yearBefore(value: string): string {
  const [year, month, day] = value.split('-').map(Number);
  return iso(utc(year - 1, month, Math.min(day, Number(lastDayOfMonth(year - 1, month).slice(8)))));
}

export const contains = (period: Period, date: string) => period.from <= date && date <= period.to;

/** The zone of a family that has none set (the server's default for a new family). */
export const DEFAULT_TIME_ZONE = 'Europe/Madrid';

/** Today's calendar date in the family's time zone, never the browser's or UTC's: late on the 31st in Madrid it is already the 1st. */
export function todayIn(timeZone: string = DEFAULT_TIME_ZONE, now = new Date()): string {
  const format = (zone: string) =>
    // en-CA writes the date as YYYY-MM-DD.
    new Intl.DateTimeFormat('en-CA', { timeZone: zone, year: 'numeric', month: '2-digit', day: '2-digit' }).format(now);
  try {
    return format(timeZone);
  } catch {
    // A zone this browser does not know.
    return format(DEFAULT_TIME_ZONE);
  }
}
