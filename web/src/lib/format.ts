/** Amounts are shown in the family's locale (es-ES) with the movement's own currency, never an assumed one. */
export function formatMoney(amount: number, currency: string): string {
  try {
    return new Intl.NumberFormat('es-ES', { style: 'currency', currency }).format(amount);
  } catch {
    return `${new Intl.NumberFormat('es-ES', { minimumFractionDigits: 2 }).format(amount)} ${currency}`;
  }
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
