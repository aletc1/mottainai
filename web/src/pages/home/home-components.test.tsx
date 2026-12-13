import { fireEvent, render, screen, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router';
import { describe, expect, it } from 'vitest';
import type { CurrencyOverview } from '@/hooks/data/dashboard';
import { KpiGrid } from './kpi-grid';
import { setLanguage } from '@/lib/i18n/language';
import { MonthlyChart } from './monthly-chart';
import { TopCategories } from './top-categories';

const flow = (over: Partial<CurrencyOverview['period']> = {}): CurrencyOverview['period'] => ({
  income: 3400,
  spending: 1240,
  toSavings: 0,
  net: 2160,
  savingsRate: 0.635,
  uncategorisedSpending: 0,
  count: 12,
  ...over
});

const overview = (over: Partial<CurrencyOverview> = {}): CurrencyOverview => ({
  currency: 'EUR',
  period: flow(),
  lastYear: {
    from: '2025-12-01',
    to: '2025-12-12',
    partial: false,
    value: flow({ income: 3269, spending: 1300, net: 1969, savingsRate: 0.6 })
  },
  average: { monthsUsed: 12, value: flow({ income: 3470, spending: 2100, net: 1370, savingsRate: 0.4 }) },
  series: [],
  topCategories: [],
  nature: { fixed: 0, essential: 0, discretionary: 0, unassigned: 0 },
  pending: { count: 0, net: 0 },
  ...over
});

const plain = (text: string | null) => (text ?? '').replace(/\s/g, ' ');

describe('KpiGrid', () => {
  it('shows the four figures in the movement currency with es-ES formatting', () => {
    render(<KpiGrid overview={overview()} inProgress={false} />);
    expect(screen.getByText('3.400,00 €', { normalizer: plain })).toBeInTheDocument();
    expect(screen.getByText('1.240,00 €', { normalizer: plain })).toBeInTheDocument();
    expect(screen.getByText('2.160,00 €', { normalizer: plain })).toBeInTheDocument();
    expect(screen.getByText('64 %', { normalizer: plain })).toBeInTheDocument();
  });

  it('writes the direction of a change in words, not only in colour', () => {
    render(<KpiGrid overview={overview()} inProgress={false} />);
    const income = screen.getByText('Income').closest('[data-slot="card"]') as HTMLElement;
    expect(within(income).getByText(/Up/)).toBeInTheDocument();
    expect(within(income).getByText(/vs the same period last year/)).toBeInTheDocument();
    const spending = screen.getByText('Spending').closest('[data-slot="card"]') as HTMLElement;
    expect(within(spending).getAllByText(/Down/).length).toBeGreaterThan(0);
  });

  it('shows how much of a typical period is behind us while the period runs', () => {
    render(<KpiGrid overview={overview()} inProgress />);
    const spending = screen.getByText('Spending').closest('[data-slot="card"]') as HTMLElement;
    expect(within(spending).getByRole('progressbar')).toHaveAttribute('aria-valuenow', '59');
    expect(within(spending).getByText(/vs the same days last year/)).toBeInTheDocument();
  });

  it('says so when the history does not reach last year', () => {
    render(<KpiGrid overview={overview({ lastYear: null, average: null })} inProgress={false} />);
    expect(screen.getAllByText(/No earlier history to compare with yet/).length).toBe(4);
  });

  it('has no savings rate when nothing came in', () => {
    render(
      <KpiGrid overview={overview({ period: flow({ income: 0, net: -10, savingsRate: null }) })} inProgress={false} />
    );
    expect(screen.getByText('—')).toBeInTheDocument();
  });
});

describe('a last year the history only partly covers', () => {
  it('tells no change from it and says why', () => {
    const partial = overview();
    partial.lastYear = { ...partial.lastYear!, partial: true };
    render(<KpiGrid overview={partial} inProgress={false} />);
    expect(screen.getAllByText(/only partly covered/)).toHaveLength(4);
    expect(screen.queryByText(/vs the same period last year/)).not.toBeInTheDocument();
  });
});

describe('a period that is still running', () => {
  it('does not set a to-date net against a whole typical period', () => {
    render(<KpiGrid overview={overview()} inProgress />);
    const net = screen.getByText('Net savings').closest('[data-slot="card"]') as HTMLElement;
    expect(within(net).queryByText(/average/)).not.toBeInTheDocument();
    expect(within(net).queryByRole('progressbar')).not.toBeInTheDocument();
  });

  it('reads the top categories as a share of what is usual, not as a fall', () => {
    render(
      <MemoryRouter>
        <TopCategories
          currency="EUR"
          colors={new Map()}
          inProgress
          linkTo={() => '/explore'}
          total={400}
          categories={[{ nodeId: 'a', name: 'Vivienda', color: null, spending: 400, average: 1000, count: 2 }]}
        />
      </MemoryRouter>
    );
    expect(screen.getByText(/of what is usual/)).toHaveTextContent('40 % of what is usual (1.000,00 €)');
    expect(screen.queryByText(/−60/)).not.toBeInTheDocument();
  });
});

describe('MonthlyChart', () => {
  const series = [
    { month: '2026-01', income: 1000, spending: 600, net: 400, partial: false },
    { month: '2026-02', income: 1000, spending: 1200, net: -200, partial: false },
    { month: '2026-03', income: 500, spending: 100, net: 400, partial: true }
  ];

  it('summarises the series in a sentence, from the full months only', () => {
    render(<MonthlyChart series={series} currency="EUR" />);
    expect(screen.getByRole('figure', { name: 'Last 12 months' })).toHaveAccessibleDescription(
      /above spending in 1 of 2 months/
    );
  });

  it('says the same in Spanish, in the legend, the panel titles and the summary', () => {
    setLanguage('es');
    render(<MonthlyChart series={series} currency="EUR" />);
    expect(screen.getByText('Neto negativo: los gastos superaron a los ingresos')).toBeInTheDocument();
    expect(screen.getByText('Ingresos y gastos')).toBeInTheDocument();
    expect(screen.getByText('Neto (ingresos menos gastos)')).toBeInTheDocument();
    expect(screen.getByText(/el neto de esos meses es/)).toBeInTheDocument();
  });

  it('says in words, in the legend and the table, which months ended below zero, and shows them in red', () => {
    render(<MonthlyChart series={series} currency="EUR" />);
    expect(screen.getByText('Net below zero: spending exceeded income')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Show table' }));
    const negative = screen.getByText(/-200,00/);
    expect(negative).toHaveClass('text-destructive');
    expect(
      screen.getAllByText(/400,00/, { selector: 'span' }).every((cell) => !cell.classList.contains('text-destructive'))
    ).toBe(true);
  });

  it('offers the same numbers as a table, with the partial month flagged', () => {
    render(<MonthlyChart series={series} currency="EUR" />);
    fireEvent.click(screen.getByRole('button', { name: 'Show table' }));
    const table = screen.getByRole('table');
    expect(within(table).getByText(/March 2026 \(partial\)/)).toBeInTheDocument();
    expect(within(table).getAllByRole('row')).toHaveLength(4);
  });
});

describe('TopCategories', () => {
  it('links every category to the explorer and gives its change against the usual', () => {
    render(
      <MemoryRouter>
        <TopCategories
          currency="EUR"
          colors={new Map([['a', '#8b5cf6']])}
          inProgress={false}
          linkTo={(id) => `/explore?node=${id ?? 'uncategorised'}`}
          total={950}
          categories={[
            { nodeId: 'a', name: 'Vivienda', color: null, spending: 900, average: 857.14, count: 3 },
            { nodeId: null, name: '', color: null, spending: 50, average: null, count: 1 }
          ]}
        />
      </MemoryRouter>
    );
    expect(screen.getByRole('link', { name: 'Vivienda' })).toHaveAttribute('href', '/explore?node=a');
    expect(screen.getByRole('link', { name: 'Uncategorised' })).toHaveAttribute('href', '/explore?node=uncategorised');
    expect(screen.getByText(/\+5 %/)).toBeInTheDocument();
    // A category with no usual figure to compare with says nothing, instead of repeating "no data" on every row.
    expect(screen.queryByText(/No data vs usual/)).not.toBeInTheDocument();
  });

  it('shows what the listed categories leave out as one more row, so the parts add up to the total', () => {
    render(
      <MemoryRouter>
        <TopCategories
          currency="EUR"
          colors={new Map()}
          inProgress={false}
          linkTo={() => '/explore'}
          total={1000}
          categories={[
            { nodeId: 'a', name: 'Vivienda', color: null, spending: 600, average: null, count: 3 },
            { nodeId: 'b', name: 'Ocio', color: null, spending: 300, average: null, count: 2 }
          ]}
        />
      </MemoryRouter>
    );
    const other = screen.getByText('Other categories').closest('li') as HTMLElement;
    expect(other).toHaveTextContent('100,00 €');
  });

  it('shows a negative remainder when refunds net against the listed categories', () => {
    render(
      <MemoryRouter>
        <TopCategories
          currency="EUR"
          colors={new Map()}
          inProgress={false}
          linkTo={() => '/explore'}
          total={850}
          categories={[{ nodeId: 'a', name: 'Vivienda', color: null, spending: 900, average: null, count: 3 }]}
        />
      </MemoryRouter>
    );
    const other = screen.getByText('Other categories').closest('li') as HTMLElement;
    expect(other).toHaveTextContent('-50,00 €');
  });

  it('adds no extra row when the categories already add up to the total', () => {
    render(
      <MemoryRouter>
        <TopCategories
          currency="EUR"
          colors={new Map()}
          inProgress={false}
          linkTo={() => '/explore'}
          total={900}
          categories={[{ nodeId: 'a', name: 'Vivienda', color: null, spending: 900, average: null, count: 3 }]}
        />
      </MemoryRouter>
    );
    expect(screen.queryByText('Other categories')).not.toBeInTheDocument();
  });
});
