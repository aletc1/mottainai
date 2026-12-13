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
import { messages } from '@/lib/i18n/messages';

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

  it('builds the source line of a block, in the interface language', () => {
    expect(sourceLine('yahoo', null, messages.en)).toBe('Yahoo Finance');
    expect(sourceLine('yahoo', '2026-12-11T17:45:00Z', messages.en)).toMatch(/^Yahoo Finance · upd\. /);
    expect(sourceLine('yahoo', '2026-12-11T17:45:00Z', messages.es)).toMatch(/^Yahoo Finance · act\. /);
    expect(sourceLine('seed', null, messages.es)).toBe('Catálogo propio');
    expect(sourceLine(null, null, messages.en)).toBe('');
  });
});

describe('labels', () => {
  it('names a product by its mark when it is an ETC or an ETN', () => {
    expect(classLabel('etp', 'etf', messages.en)).toBe('ETF');
    expect(classLabel('etp', 'etc', messages.en)).toBe('ETC');
    expect(classLabel('commodity', null, messages.en)).toBe('Commodity');
    expect(classLabel('commodity', null, messages.es)).toBe('Materia prima');
    expect(classLabel('index', null, messages.es)).toBe('Índice');
  });

  it('explains a notice in words, in either language, and never shows its code', () => {
    expect(describeNotice('quote:rate-limited', messages.en)).toMatch(/the quote.*limiting/);
    expect(describeNotice('quote:rate-limited', messages.es)).toMatch(/cotización.*limita/);
    expect(describeNotice('history:timeout', messages.es)).toMatch(/histórico/);
    expect(describeNotice('instrument:inactive', messages.es)).toMatch(/ya no figura/);
    expect(describeNotice('quote:rate-limited', messages.en)).not.toMatch(/rate-limited/);
  });
});
