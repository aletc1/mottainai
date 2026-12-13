import { useMemo } from 'react';
import { useSearchParams } from 'react-router';
import { isGuid } from '@/lib/utils';
import { useToday } from '@/hooks/use-today';
import { useLanguage } from '@/lib/i18n/use-t';
import { parsePeriod, type Period } from '@/lib/period';

/** `''` is the whole family, `joint` the shared accounts, anything else a member's id. */
export type Holder = '' | 'joint' | string;

export function parseHolder(value: string | null): Holder {
  if (value === 'joint') return 'joint';
  return isGuid(value ?? undefined) ? (value as string) : '';
}

/** The query string the dashboard API takes for a period and a holder. */
export function apiFilters(period: Pick<Period, 'from' | 'to'>, holder: Holder): string {
  const params = new URLSearchParams({ from: period.from, to: period.to });
  if (holder) params.set('holder', holder);
  return params.toString();
}

/** The same filters for the movement list: a person is `holderId`, the shared accounts are `joint`. */
export function transactionFilters(period: Pick<Period, 'from' | 'to'>, holder: Holder): URLSearchParams {
  const params = new URLSearchParams({ from: period.from, to: period.to, status: 'Booked' });
  if (holder === 'joint') params.set('joint', 'true');
  else if (holder) params.set('holderId', holder);
  return params;
}

/** The address of the movements behind a figure, for the period and holder in force. Extra keys narrow it further. */
export function movementsLink(period: Period, holder: Holder, extra: Record<string, string> = {}): string {
  const params = transactionFilters(period, holder);
  for (const [key, value] of Object.entries(extra)) params.set(key, value);
  return `/transactions?${params.toString()}`;
}

/**
 * The period and the holder every dashboard view is about, kept in the address (`?p=2026-12&h=<member id>|joint`) so a view can be shared and
 * survives a reload. Missing or malformed values fall back to this month and the whole family. The holder is never "me": a shared link would mean
 * somebody else.
 */
export function useDashboardFilters() {
  const [params, setParams] = useSearchParams();
  const today = useToday();
  const language = useLanguage();
  const key = params.get('p');
  // The label is in the language of the moment, so a switch makes the period again.
  // eslint-disable-next-line react-hooks/exhaustive-deps
  const period = useMemo(() => parsePeriod(key, today), [key, today, language]);
  const holder = parseHolder(params.get('h'));

  function update(change: (next: URLSearchParams) => void) {
    const next = new URLSearchParams(params);
    change(next);
    setParams(next, { replace: true });
  }

  return {
    period,
    holder,
    today,
    setPeriod: (value: Period) => update((next) => next.set('p', value.key)),
    setHolder: (value: Holder) =>
      update((next) => {
        if (value) next.set('h', value);
        else next.delete('h');
      }),
    /** `?p=…&h=…` of the current view, to carry to another dashboard page; empty when both are the defaults. */
    search: (() => {
      const carried = new URLSearchParams();
      if (key) carried.set('p', period.key);
      if (holder) carried.set('h', holder);
      const text = carried.toString();
      return text ? `?${text}` : '';
    })(),
    api: apiFilters(period, holder)
  };
}
