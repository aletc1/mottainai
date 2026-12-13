import { describe, expect, it } from 'vitest';
import type { MoneyFlowLine } from '@/hooks/data/dashboard';
import { toSteps } from './money-flow';

const line = (kind: MoneyFlowLine['kind'], amount: number): MoneyFlowLine => ({
  kind,
  nodeId: null,
  name: null,
  amount,
  count: 0
});

describe('toSteps', () => {
  it('floats each step from where the running total was to where it is', () => {
    const steps = toSteps([
      line('Income', 1000),
      line('Spending', -300),
      line('Net', 700),
      line('Saving', -400),
      line('Transfer', 300),
      line('OwnAccounts', 0),
      line('Change', 600)
    ]);
    expect(steps.map((s) => [s.low, s.high, s.direction])).toEqual([
      [0, 1000, 'in'],
      [700, 1000, 'out'],
      [0, 700, 'total'],
      [300, 700, 'out'],
      [300, 600, 'in'],
      [600, 600, 'in'],
      [0, 600, 'total']
    ]);
  });

  it('keeps what is left after each step, a total being its own figure', () => {
    const steps = toSteps([line('Income', 1000), line('Spending', -300), line('Net', 700), line('Saving', -400)]);
    expect(steps.map((s) => s.balance)).toEqual([1000, 700, 700, 300]);
  });

  it('lets a step cross zero when savings take the total below it', () => {
    const steps = toSteps([
      line('Income', 100),
      line('Spending', -50),
      line('Net', 50),
      line('Saving', -200),
      line('Change', -150)
    ]);
    expect([steps[3].low, steps[3].high]).toEqual([-150, 50]);
    expect([steps[4].low, steps[4].high, steps[4].direction]).toEqual([-150, 0, 'total']);
  });
});
