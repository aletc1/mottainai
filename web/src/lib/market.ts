/** The key of an instrument in an address: an ISIN, or a seed key such as `cash-trade-republic`. The same shape the API accepts; anything else never reaches a request. */
const KEY = /^([A-Z]{2}[A-Z0-9]{9}[0-9]|[a-z][a-z0-9-]{1,40})$/;

export function isMarketKey(value: string | undefined): value is string {
  return value !== undefined && KEY.test(value);
}

export type AssetClass = 'stock' | 'etp' | 'crypto' | 'index' | 'commodity' | 'cash' | 'other';

/** The chips of the explorer, in order. `other` is shown only when something is in it. */
export const CLASS_CHIPS: { value: AssetClass; label: string }[] = [
  { value: 'stock', label: 'Acciones' },
  { value: 'etp', label: 'ETFs' },
  { value: 'crypto', label: 'Cripto' },
  { value: 'index', label: 'Índices' },
  { value: 'commodity', label: 'Materias primas' },
  { value: 'cash', label: 'Cuenta remunerada' },
  { value: 'other', label: 'Otros' }
];

const SINGULAR: Record<AssetClass, string> = {
  stock: 'Acción',
  etp: 'ETF',
  crypto: 'Cripto',
  index: 'Índice',
  commodity: 'Materia prima',
  cash: 'Cuenta remunerada',
  other: 'Otro'
};

/** The badge of a card: an ETF says whether it is an ETC or an ETN when it is one. */
export function classLabel(assetClass: string, etpKind?: string | null): string {
  if (assetClass === 'etp' && etpKind) return etpKind.toUpperCase();
  return SINGULAR[assetClass as AssetClass] ?? 'Otro';
}

export function isAssetClass(value: string | null | undefined): value is AssetClass {
  return CLASS_CHIPS.some((chip) => chip.value === value);
}

const SOURCE_NAMES: Record<string, string> = {
  yahoo: 'Yahoo Finance',
  finnhub: 'Finnhub',
  fmp: 'Financial Modeling Prep',
  wikipedia: 'Wikipedia',
  ecb: 'BCE',
  xetra: 'Deutsche Börse (Xetra)',
  openfigi: 'OpenFIGI',
  seed: 'Catálogo propio'
};

export function sourceName(source: string | null | undefined): string {
  if (!source) return '';
  return SOURCE_NAMES[source.toLowerCase()] ?? source;
}

const UPDATED = new Intl.DateTimeFormat('es-ES', {
  day: 'numeric',
  month: 'short',
  hour: '2-digit',
  minute: '2-digit'
});

/** `act. 11 dic, 17:45`. */
export function formatUpdated(value: string | null | undefined): string {
  return value ? `act. ${UPDATED.format(new Date(value)).replace('.', '')}` : '';
}

/** `Yahoo Finance · act. 11 dic, 17:45`: what each block of the page says about where its figures come from. */
export function sourceLine(source: string | null | undefined, fetchedAt: string | null | undefined): string {
  return [sourceName(source), formatUpdated(fetchedAt)].filter(Boolean).join(' · ');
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

/** `2026-01-14T00:00:00+00:00` is `14 ene 2026`; an intraday time keeps its hour. */
export function formatPointDate(value: string, intraday = false): string {
  const date = new Date(value);
  return intraday
    ? date.toLocaleTimeString('es-ES', { hour: '2-digit', minute: '2-digit' })
    : date
        .toLocaleDateString('es-ES', { day: 'numeric', month: 'short', year: 'numeric', timeZone: 'UTC' })
        .replace(/\./g, '');
}

/** Spanish for the technical notices the API attaches to a page (`quote:rate-limited`). */
export function describeNotice(notice: string): string {
  if (notice === 'instrument:inactive') return 'Este activo ya no figura en el catálogo.';
  const [part, code] = notice.split(':');
  const what: Record<string, string> = {
    quote: 'la cotización',
    history: 'el histórico',
    profile: 'los datos de la empresa',
    description: 'la descripción',
    dividends: 'los dividendos'
  };
  const why =
    code === 'rate-limited'
      ? 'la fuente nos limita las peticiones ahora mismo'
      : code === 'timeout'
        ? 'la fuente tarda demasiado'
        : 'la fuente no respondió';
  return `No hemos podido actualizar ${what[part] ?? 'algunos datos'}: ${why}. Se muestra lo último guardado.`;
}
