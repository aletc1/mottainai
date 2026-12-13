/** The change from a reference to a current figure, as a ratio of the reference; null when there is nothing to compare with. */
export function changeRatio(current: number, reference: number | null | undefined): number | null {
  if (reference === null || reference === undefined || reference === 0) return null;
  return (current - reference) / Math.abs(reference);
}

export type Direction = 'up' | 'down' | 'flat';

export function directionOf(ratio: number): Direction {
  const rounded = Math.round(ratio * 100);
  return rounded > 0 ? 'up' : rounded < 0 ? 'down' : 'flat';
}

/** How much of a typical period is already behind us, as a ratio; null without a typical one. */
export function progress(current: number, typical: number | null | undefined): number | null {
  return typical && typical > 0 ? current / typical : null;
}

/** Last day of the month containing a `yyyy-mm-dd`, as a day number. */
export function daysInMonthOf(date: string): number {
  const [year, month] = date.split('-').map(Number);
  return new Date(Date.UTC(year, month, 0)).getUTCDate();
}
