import { describe, expect, it } from 'vitest';
import { changeRatio, daysInMonthOf, directionOf, progress } from './cashflow';

describe('changeRatio', () => {
  it('is the change over the reference', () => {
    expect(changeRatio(104, 100)).toBeCloseTo(0.04);
    expect(changeRatio(80, 100)).toBeCloseTo(-0.2);
  });

  it('measures against the size of a negative reference', () => {
    expect(changeRatio(-50, -100)).toBeCloseTo(0.5);
  });

  it('says nothing without a reference to compare with', () => {
    expect(changeRatio(10, null)).toBeNull();
    expect(changeRatio(10, 0)).toBeNull();
  });
});

describe('directionOf', () => {
  it('calls a change that rounds to zero flat', () => {
    expect(directionOf(0.004)).toBe('flat');
    expect(directionOf(0.02)).toBe('up');
    expect(directionOf(-0.02)).toBe('down');
  });
});

describe('progress and months', () => {
  it('is how far a typical period the figure already is', () => {
    expect(progress(59, 100)).toBeCloseTo(0.59);
    expect(progress(5, null)).toBeNull();
    expect(progress(5, 0)).toBeNull();
  });

  it('knows the length of the month', () => {
    expect(daysInMonthOf('2026-02-10')).toBe(28);
    expect(daysInMonthOf('2024-02-10')).toBe(29);
    expect(daysInMonthOf('2026-12-31')).toBe(31);
  });
});
