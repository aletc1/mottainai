import type { MoneyFlowLine } from '@/hooks/data/dashboard';

/** One bar of the waterfall: it floats from `low` to `high`, so it can cross zero when savings and loans take the running total below it. */
export interface FlowStep {
  line: MoneyFlowLine;
  low: number;
  high: number;
  /** `in` raises the running total, `out` lowers it, `total` is a subtotal or the final figure standing on zero. */
  direction: 'in' | 'out' | 'total';
  /** What is left after this step: the running total, or the figure itself for a subtotal. */
  balance: number;
}

/** Turns the API's signed lines into floating bars. The running total starts at nothing and each step moves it; a total is drawn from zero and resets the running total to itself. */
export function toSteps(lines: MoneyFlowLine[]): FlowStep[] {
  let running = 0;
  return lines.map((line) => {
    if (line.kind === 'Net' || line.kind === 'Change') {
      running = line.amount;
      return {
        line,
        low: Math.min(0, line.amount),
        high: Math.max(0, line.amount),
        direction: 'total',
        balance: running
      };
    }
    const from = running;
    running += line.amount;
    return {
      line,
      low: Math.min(from, running),
      high: Math.max(from, running),
      direction: line.amount >= 0 ? 'in' : 'out',
      balance: running
    };
  });
}
