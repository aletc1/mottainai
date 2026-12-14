import { describe, expect, it } from 'vitest';
import {
  amountTone,
  formatAgo,
  formatChange,
  formatDate,
  formatMoney,
  formatMoneyShort,
  formatMonth,
  formatMonthShort,
  formatPercent
} from './format';

// Intl puts a no-break space before the currency symbol; compare with ordinary spaces.
const plain = (value: string) => value.replace(/[\u00a0\u202f]/g, ' ');

describe('amountTone', () => {
  it('is red for money out, green for money in, and nothing for zero', () => {
    expect(amountTone(-12.5)).toBe('text-destructive');
    expect(amountTone(40)).toContain('text-emerald');
    expect(amountTone(0)).toBe('');
  });

  it('judges what is shown: an amount that rounds to 0,00 has no colour', () => {
    expect(amountTone(-0.004)).toBe('');
    expect(amountTone(0.004)).toBe('');
    expect(amountTone(-0.006)).toBe('text-destructive');
  });
});

describe('formatMoney', () => {
  it('never shows a sign on nothing', () => {
    expect(plain(formatMoney(-0, 'EUR'))).toBe('0,00 €');
    expect(plain(formatMoney(-0.004, 'EUR'))).toBe('0,00 €');
    expect(plain(formatMoney(-12.5, 'EUR'))).toBe('-12,50 €');
    expect(plain(formatMoneyShort(-0.2, 'EUR'))).toBe('0 €');
  });

  it('groups thousands even for four digits, with a decimal comma', () => {
    expect(plain(formatMoney(1234.56, 'EUR'))).toBe('1.234,56 €');
    expect(plain(formatMoney(1234567.5, 'EUR'))).toBe('1.234.567,50 €');
  });

  it('keeps the sign of the movement', () => {
    expect(plain(formatMoney(-84.2, 'EUR'))).toBe('-84,20 €');
  });

  it('uses the currency it is given, never an assumed one', () => {
    expect(plain(formatMoney(1500, 'DKK'))).toMatch(/^1\.500,00 (DKK|kr\.?)$/);
  });

  it('survives a code Intl does not know', () => {
    expect(plain(formatMoney(12.5, 'zz'))).toContain('12,50');
  });
});

describe('formatMoneyShort', () => {
  it('drops the cents', () => {
    expect(plain(formatMoneyShort(1234.56, 'EUR'))).toBe('1.235 €');
  });
});

describe('percentages', () => {
  it('writes a ratio as es-ES percent', () => {
    expect(plain(formatPercent(0.1234))).toBe('12 %');
    expect(plain(formatPercent(0.1234, 1))).toBe('12,3 %');
  });

  it('writes a change with an explicit sign', () => {
    expect(plain(formatChange(0.04))).toBe('+4 %');
    expect(plain(formatChange(-0.12))).toBe('−12 %');
    expect(plain(formatChange(0))).toBe('0 %');
  });
});

describe('dates', () => {
  it('shows a date-only value as written, whatever the time zone', () => {
    expect(formatDate('2026-11-03')).toBe('3/11/2026');
  });

  it('names months in the language of the screen', () => {
    expect(formatMonth('2026-12', 'es')).toBe('diciembre de 2026');
    expect(formatMonthShort('2026-03', 'es')).toBe('mar');
    expect(formatMonth('2026-12', 'en')).toBe('December 2026');
    expect(formatMonthShort('2026-03', 'en')).toBe('Mar');
  });

  it('says how long ago in the language of the screen', () => {
    const fiveMinutesAgo = new Date(Date.now() - 5 * 60_000).toISOString();
    expect(formatAgo(fiveMinutesAgo, 'en')).toBe('5 min ago');
    expect(formatAgo(fiveMinutesAgo, 'es')).toBe('hace 5 min');
    expect(formatAgo(null, 'es')).toBe('nunca');
  });
});
