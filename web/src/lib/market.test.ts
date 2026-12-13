import { describe, expect, it } from 'vitest';
import {
  classLabel,
  describeNotice,
  formatPercentPoints,
  formatPrice,
  formatRatio,
  formatSignedRatio,
  isMarketKey,
  sourceLine
} from '@/lib/market';

describe('isMarketKey', () => {
  it.each(['US0378331005', 'ES0000000001', 'cash-trade-republic', 'bitcoin'])('accepts %s', (key) =>
    expect(isMarketKey(key)).toBe(true)
  );
  it.each(['../etc', 'us0378331005X', 'A', 'US037833100', 'a b', '', 'Bitcoin'])('refuses %s', (key) =>
    expect(isMarketKey(key)).toBe(false)
  );
  it('refuses an absent parameter', () => expect(isMarketKey(undefined)).toBe(false));
});

describe('formatting', () => {
  it('writes ratios and signed ratios with a decimal comma and the direction in the sign', () => {
    expect(formatRatio(0.147)).toMatch(/^14,7\s?%$/);
    expect(formatSignedRatio(0.147)).toMatch(/^\+14,7\s?%$/);
    expect(formatSignedRatio(-0.032)).toMatch(/^−3,2\s?%$/);
    expect(formatSignedRatio(0)).toMatch(/^0,0\s?%$/);
  });

  it('reads the source change as points of percent', () => {
    expect(formatPercentPoints(0.4)).toMatch(/^\+0,40\s?%$/);
    expect(formatPercentPoints(-1.25)).toMatch(/^−1,25\s?%$/);
  });

  it('shows the cents of a small price', () => {
    expect(formatPrice(1234.5, 'EUR')).toMatch(/1\.234,50/);
    expect(formatPrice(0.00123456, 'EUR')).toMatch(/0,00123456/);
  });

  it('builds the source line of a block', () => {
    expect(sourceLine('yahoo', null)).toBe('Yahoo Finance');
    expect(sourceLine('yahoo', '2026-12-11T17:45:00Z')).toMatch(/^Yahoo Finance · act\. /);
    expect(sourceLine(null, null)).toBe('');
  });
});

describe('labels', () => {
  it('names a product by its mark when it is an ETC or an ETN', () => {
    expect(classLabel('etp', 'etf')).toBe('ETF');
    expect(classLabel('etp', 'etc')).toBe('ETC');
    expect(classLabel('commodity')).toBe('Materia prima');
    expect(classLabel('index')).toBe('Índice');
  });

  it('explains a notice in Spanish and never shows its code', () => {
    expect(describeNotice('quote:rate-limited')).toMatch(/cotización.*limita/);
    expect(describeNotice('history:timeout')).toMatch(/histórico/);
    expect(describeNotice('instrument:inactive')).toMatch(/ya no figura/);
    expect(describeNotice('quote:rate-limited')).not.toMatch(/rate-limited/);
  });
});
