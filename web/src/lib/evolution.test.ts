import { describe, expect, it } from 'vitest';
import type { EvolutionBucket } from '@/hooks/data/classification';
import { currenciesOf, directionSign, prepareEvolution } from './evolution';

const part = (role: 'Child' | 'Self', nodeId: string, name: string, total: number | null) => ({
  nodeId,
  name,
  path: name,
  role,
  totals: total === null ? [] : [{ currency: 'EUR', total, count: 1 }]
});

const year = (y: number, salary: number | null, taxes: number | null, partial = false): EvolutionBucket => ({
  period: String(y),
  start: `${y}-01-01`,
  end: `${y}-12-31`,
  partial,
  totals: salary === null && taxes === null ? [] : [{ currency: 'EUR', total: (salary ?? 0) + (taxes ?? 0), count: 2 }],
  breakdown: [
    part('Child', 's', 'Salary', salary),
    part('Child', 't', 'Taxes', taxes),
    part('Self', 'h', 'Housekeeping', null)
  ]
});

const buckets = [
  year(2022, null, null),
  year(2023, -7800, -1800, true),
  year(2024, -8112, -1872),
  year(2025, -8436, -1950),
  year(2026, -4000, -900, true),
  year(2027, null, null)
];

describe('prepareEvolution', () => {
  it('drops the empty ends and plots money out as positive', () => {
    const evo = prepareEvolution(buckets, 'EUR', -1, 'year');
    expect(evo.rows.map((r) => r.period)).toEqual(['2023', '2024', '2025', '2026']);
    expect(evo.rows[1].total).toBe(9984);
    expect(evo.rows[1].parts).toEqual({ 'Child:s': 8112, 'Child:t': 1872 });
  });

  it('keeps the parts that matter and drops the ones that are zero everywhere', () => {
    expect(prepareEvolution(buckets, 'EUR', -1, 'year').series.map((s) => s.name)).toEqual(['Salary', 'Taxes']);
  });

  it('adds up: the parts of each row sum to its total', () => {
    for (const row of prepareEvolution(buckets, 'EUR', -1, 'year').rows) {
      expect(Object.values(row.parts).reduce((a, b) => a + b, 0)).toBeCloseTo(row.total);
    }
  });

  it('compares each year with the one before, only when both are whole', () => {
    const rows = prepareEvolution(buckets, 'EUR', -1, 'year').rows;
    expect(rows[0].yoy).toBeNull(); // nothing before it
    expect(rows[1].yoy).toBeNull(); // the year before (2023) is partial
    expect(rows[2].yoy).toBeCloseTo((10386 - 9984) / 9984);
    expect(rows[3].yoy).toBeNull(); // 2026 is partial itself
    expect([rows[0].partial, rows[1].partial, rows[2].partial, rows[3].partial]).toEqual([true, false, false, true]);
  });

  it('compares a month with the same month a year earlier', () => {
    const months: EvolutionBucket[] = Array.from({ length: 14 }, (_, i) => ({
      period: `m${i}`,
      start: '2025-01-01',
      end: '2025-01-31',
      partial: false,
      totals: [{ currency: 'EUR', total: i === 0 ? -100 : i === 12 ? -150 : -10, count: 1 }],
      breakdown: []
    }));
    const rows = prepareEvolution(months, 'EUR', -1, 'month').rows;
    expect(rows[12].yoy).toBeCloseTo(0.5);
    expect(rows[13].yoy).toBeCloseTo(0); // -10 against -10: unchanged
  });

  it('has nothing for a currency that never appears', () => {
    expect(prepareEvolution(buckets, 'DKK', -1, 'year').rows).toEqual([]);
  });
});

describe('currenciesOf and directionSign', () => {
  it('lists the currencies in the order seen', () => {
    expect(currenciesOf(buckets)).toEqual(['EUR']);
  });

  it('turns spending over and keeps income', () => {
    expect(directionSign('Expense', -5)).toBe(-1);
    expect(directionSign('Income', 5)).toBe(1);
    expect(directionSign(null, -5)).toBe(-1);
    expect(directionSign(null, 5)).toBe(1);
  });
});
