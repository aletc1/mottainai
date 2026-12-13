import { describe, expect, it } from 'vitest';
import { setLanguage } from '@/lib/i18n/language';
import { addDays, contains, currentPeriod, daysBetween, parsePeriod, shiftPeriod, todayIn, yearBefore } from './period';

const today = '2026-12-12';

describe('parsePeriod', () => {
  it('reads a month', () => {
    const p = parsePeriod('2026-02', today);
    expect([p.kind, p.from, p.to, p.key]).toEqual(['month', '2026-02-01', '2026-02-28', '2026-02']);
  });

  it('reads a quarter, a year and a custom range', () => {
    expect(parsePeriod('2026-Q4', today)).toMatchObject({ kind: 'quarter', from: '2026-10-01', to: '2026-12-31' });
    expect(parsePeriod('2024', today)).toMatchObject({ kind: 'year', from: '2024-01-01', to: '2024-12-31' });
    expect(parsePeriod('2026-01-05..2026-02-10', today)).toMatchObject({
      kind: 'custom',
      from: '2026-01-05',
      to: '2026-02-10'
    });
  });

  it('knows leap years', () => {
    expect(parsePeriod('2024-02', today).to).toBe('2024-02-29');
  });

  it.each([
    null,
    '',
    'nonsense',
    '0050-02',
    '0050',
    '0050-Q1',
    '0050-01-01..0050-02-01',
    '2026-13',
    '2026-Q5',
    '2026-02-30..2026-03-01',
    '2026-03-10..2026-03-01'
  ])('falls back to the current month for %s', (value) => {
    expect(parsePeriod(value, today)).toMatchObject({ kind: 'month', from: '2026-12-01', to: '2026-12-31' });
  });
});

describe('shiftPeriod', () => {
  it('moves across a year boundary', () => {
    expect(shiftPeriod(parsePeriod('2026-12', today), 1).key).toBe('2027-01');
    expect(shiftPeriod(parsePeriod('2026-01', today), -1).key).toBe('2025-12');
    expect(shiftPeriod(parsePeriod('2026-Q1', today), -1).key).toBe('2025-Q4');
    expect(shiftPeriod(parsePeriod('2026-Q4', today), 1).key).toBe('2027-Q1');
    expect(shiftPeriod(parsePeriod('2026', today), -1).key).toBe('2025');
  });

  it('moves a custom range by its own length', () => {
    expect(shiftPeriod(parsePeriod('2026-01-01..2026-01-10', today), 1).key).toBe('2026-01-11..2026-01-20');
  });
});

describe('dates', () => {
  it('adds days and counts them', () => {
    expect(addDays('2026-12-31', 1)).toBe('2027-01-01');
    expect(daysBetween('2026-01-01', '2026-01-31')).toBe(30);
  });

  it('goes one year back, clamping 29 February', () => {
    expect(yearBefore('2026-12-12')).toBe('2025-12-12');
    expect(yearBefore('2024-02-29')).toBe('2023-02-28');
  });

  it('knows what contains a date', () => {
    expect(contains(currentPeriod('month', today), today)).toBe(true);
    expect(contains(currentPeriod('month', today), '2026-11-30')).toBe(false);
  });

  it("writes the date of the family's zone, not UTC's", () => {
    // 23:30 UTC on 31 March is 01:30 on 1 April in Madrid (summer time); in winter the offset is one hour.
    expect(todayIn('Europe/Madrid', new Date('2026-03-31T23:30:00Z'))).toBe('2026-04-01');
    expect(todayIn('Europe/Madrid', new Date('2026-03-31T21:59:00Z'))).toBe('2026-03-31');
    expect(todayIn('Europe/Madrid', new Date('2026-12-31T23:30:00Z'))).toBe('2027-01-01');
    expect(todayIn('UTC', new Date('2026-03-31T23:30:00Z'))).toBe('2026-03-31');
  });

  it('falls back to Madrid for a zone it does not know, and when none is given', () => {
    expect(todayIn('Not/AZone', new Date('2026-03-31T23:30:00Z'))).toBe('2026-04-01');
    expect(todayIn(undefined, new Date('2026-03-31T23:30:00Z'))).toBe('2026-04-01');
  });
});

describe('the label of a period', () => {
  it('follows the language the period was made in', () => {
    expect(parsePeriod('2026-Q4', today).label).toBe('Q4 2026');
    setLanguage('es');
    expect(parsePeriod('2026-Q4', today).label).toBe('T4 2026');
    expect(parsePeriod('2026-03', today).label).toBe('marzo de 2026');
  });
});
