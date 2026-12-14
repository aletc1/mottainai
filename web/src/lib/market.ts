import { getLanguage } from '@/lib/i18n/language';
import { currentMessages } from '@/lib/i18n/use-t';
import type { Messages } from '@/lib/i18n/messages';

/** The key of an instrument in an address: an ISIN, or a seed key such as `cash-trade-republic`. The same shape the API accepts; anything else never reaches a request. */
const KEY = /^([A-Z]{2}[A-Z0-9]{9}[0-9]|[a-z][a-z0-9-]{1,40})$/;

/** Looks like an ISIN (the server also checks its check digit): the only text for which the explorer offers to add an asset the catalogue does not list. */
export function isIsinLike(value: string): boolean {
  return /^[A-Za-z]{2}[A-Za-z0-9]{9}[0-9]$/.test(value.trim());
}

export function isMarketKey(value: string | undefined): value is string {
  return value !== undefined && KEY.test(value);
}

export type AssetClass = 'stock' | 'etp' | 'crypto' | 'index' | 'commodity' | 'cash' | 'other';

/** The chips of the explorer, in order (their labels are in the dictionary). `other` is shown only when something is in it. */
export const CLASS_CHIPS: AssetClass[] = ['stock', 'etp', 'crypto', 'index', 'commodity', 'cash', 'other'];

/** The badge of a card: an ETF says whether it is an ETC or an ETN when it is one. */
export function classLabel(assetClass: string, etpKind: string | null | undefined, t: Messages): string {
  if (assetClass === 'etp' && etpKind) return etpKind.toUpperCase();
  return t.market.badge[(isAssetClass(assetClass) ? assetClass : 'other') as AssetClass];
}

export function isAssetClass(value: string | null | undefined): value is AssetClass {
  return CLASS_CHIPS.includes(value as AssetClass);
}

const SOURCE_NAMES: Record<string, string> = {
  yahoo: 'Yahoo Finance',
  finnhub: 'Finnhub',
  fmp: 'Financial Modeling Prep',
  wikipedia: 'Wikipedia',
  ecb: 'ECB',
  xetra: 'Deutsche Börse (Xetra)',
  frankfurt: 'Deutsche Börse (Frankfurt)',
  'yahoo-fundamentals': 'Yahoo Finance',
  openfigi: 'OpenFIGI',
  sec: 'SEC',
  esef: 'ESEF'
};

export function sourceName(source: string | null | undefined, t: Messages = currentMessages()): string {
  if (!source) return '';
  return source.toLowerCase() === 'seed' ? t.market.sources.seed : (SOURCE_NAMES[source.toLowerCase()] ?? source);
}

/** Month names follow the interface language; the numbers stay es-ES like the rest of the app. */
const locale = () => (getLanguage() === 'es' ? 'es-ES' : 'en-GB');

/** `upd. 11 Dec, 17:45`. */
export function formatUpdated(value: string | null | undefined, t: Messages = currentMessages()): string {
  if (!value) return '';
  const text = new Intl.DateTimeFormat(locale(), { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' })
    .format(new Date(value))
    .replace('.', '');
  return `${t.market.page.updated} ${text}`;
}

/** `Yahoo Finance · upd. 11 Dec, 17:45`: what each block of the page says about where its figures come from. */
export function sourceLine(
  source: string | null | undefined,
  fetchedAt: string | null | undefined,
  t: Messages = currentMessages()
): string {
  return [sourceName(source, t), formatUpdated(fetchedAt, t)].filter(Boolean).join(' · ');
}

/** A short date for a block header (`11 Dec`). */
export function formatShortDate(value: string): string {
  return new Date(value).toLocaleDateString(locale(), { day: 'numeric', month: 'short' }).replace('.', '');
}

const NUMBER = new Intl.NumberFormat('es-ES', { maximumFractionDigits: 2, useGrouping: 'always' });
const NUMBER_FINE = new Intl.NumberFormat('es-ES', { maximumFractionDigits: 8, useGrouping: 'always' });

/** A price: two decimals, more when the price is small (a coin worth cents shows its cents). */
export function formatPrice(value: number, currency: string): string {
  const digits = Math.abs(value) >= 1 ? 2 : Math.abs(value) >= 0.01 ? 4 : 8;
  try {
    return new Intl.NumberFormat('es-ES', {
      style: 'currency',
      currency,
      minimumFractionDigits: 2,
      maximumFractionDigits: digits,
      useGrouping: 'always'
    }).format(value);
  } catch {
    return `${(digits > 2 ? NUMBER_FINE : NUMBER).format(value)} ${currency}`;
  }
}

/** A ratio (`0.147`) as `14,7 %`. */
export function formatRatio(value: number, digits = 1): string {
  return new Intl.NumberFormat('es-ES', {
    style: 'percent',
    minimumFractionDigits: digits,
    maximumFractionDigits: digits
  }).format(value);
}

/** A signed ratio (`+14,7 %`, `−3,2 %`): the direction never depends on a colour. */
export function formatSignedRatio(value: number, digits = 1): string {
  const rounded = Number(value.toFixed(digits + 2));
  const sign = rounded > 0 ? '+' : rounded < 0 ? '−' : '';
  return `${sign}${formatRatio(Math.abs(value), digits)}`;
}

/** The source gives the day's change as a percentage (`0.4` is 0,4 %). */
export function formatPercentPoints(value: number, digits = 2): string {
  return formatSignedRatio(value / 100, digits);
}

export function formatCompactVolume(value: number): string {
  return new Intl.NumberFormat('es-ES', { notation: 'compact', maximumFractionDigits: 1 }).format(value);
}

/** `2026-01-14T00:00:00+00:00` is `14 Jan 2026`; an intraday time keeps its hour. */
export function formatPointDate(value: string, intraday = false): string {
  const date = new Date(value);
  return intraday
    ? date.toLocaleTimeString('es-ES', { hour: '2-digit', minute: '2-digit' })
    : date
        .toLocaleDateString(locale(), { day: 'numeric', month: 'short', year: 'numeric', timeZone: 'UTC' })
        .replace(/\./g, '');
}

/** The technical notices the API attaches to a page (`quote:rate-limited`), in words. */
export function describeNotice(notice: string, t: Messages): string {
  if (notice === 'instrument:inactive') return t.market.notices.inactive;
  const [part, code] = notice.split(':');
  const what = t.market.notices.what;
  const why = t.market.notices.why;
  return t.market.notices.couldNotUpdate(
    what[(part in what ? part : 'other') as keyof typeof what],
    code === 'rate-limited'
      ? why.rateLimited
      : code === 'timeout'
        ? why.timeout
        : code === 'personal-use-disabled'
          ? why.personalUseOff
          : why.other
  );
}

/** The name of a sector or industry in the interface language: the taxonomy stores keys, the dictionaries name them. An unknown key (a taxonomy newer than this build) has no name. */
export function taxonomyName(
  sectorKey: string | null | undefined,
  industryKey: string | null | undefined,
  t: Messages = currentMessages()
): string | null {
  const industries = t.market.industries as Record<string, string>;
  const sectors = t.market.sectors as Record<string, string>;
  if (industryKey && Object.hasOwn(industries, industryKey)) return industries[industryKey];
  if (sectorKey && Object.hasOwn(sectors, sectorKey)) return sectors[sectorKey];
  return null;
}

/** The line under a card's name: a stock says its sector or industry (in the interface language), anything else keeps the catalogue's own subtitle. */
export function cardSubtitle(
  instrument: { assetClass: string; subtitle: string | null; sectorKey?: string | null; industryKey?: string | null },
  t: Messages = currentMessages()
): string | null {
  if (instrument.assetClass === 'stock') {
    return taxonomyName(instrument.sectorKey, instrument.industryKey, t) ?? instrument.subtitle;
  }
  return instrument.subtitle;
}
