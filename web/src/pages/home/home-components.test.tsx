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
  average: {
    monthsUsed: 12,
    value: flow({ income: 3470, spending: 2100, net: 1370, savingsRate: 0.4 }),
    toDate: null
  },
  series: [],
  topCategories: [],
  topIncome: [],
  nature: { fixed: 0, essential: 0, discretionary: 0, variable: 0, unassigned: 0 },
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

  it('reads a running period against the usual to date, as an arrow and a signed change', () => {
    const running = overview();
    running.average = {
      ...running.average!,
      toDate: flow({ income: 1735, spending: 1050, net: 685, savingsRate: 0.4 })
    };
    render(<KpiGrid overview={running} inProgress />);
    const spending = screen.getByText('Spending').closest('[data-slot="card"]') as HTMLElement;
    // 1.240 spent against 1.050 usual to date: 18 % more, not "59 % of a typical month".
    expect(within(spending).getByText(/\+18 %/)).toBeInTheDocument();
    expect(within(spending).getByText(/vs usual to date \(1\.050,00 €\)/)).toBeInTheDocument();
    expect(within(spending).queryByRole('progressbar')).not.toBeInTheDocument();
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

describe('coverage of a last year the history only partly covers', () => {
  it('says the day the history starts and lists how far back each account reaches', () => {
    const partial = overview();
    partial.lastYear = { ...partial.lastYear!, partial: true };
    render(
      <KpiGrid
        overview={partial}
        inProgress={false}
        coverage={{
          historyStart: '2025-12-03',
          accounts: [
            {
              accountId: 'a',
              displayName: 'Cuenta nómina',
              name: null,
              product: null,
              ibanMasked: null,
              first: '2025-12-03',
              last: '2026-03-14'
            },
            {
              accountId: 'b',
              displayName: 'Tarjeta',
              name: null,
              product: null,
              ibanMasked: null,
              first: null,
              last: null
            }
          ]
        }}
      />
    );
    expect(screen.getAllByText(/the history starts on 3\/12\/2025/)).toHaveLength(4);
    expect(screen.getAllByText('Cuenta nómina')).toHaveLength(4);
    expect(screen.getAllByText('3/12/2025 – 14/3/2026')).toHaveLength(4);
    expect(screen.getAllByText('no movements yet')).toHaveLength(4);
  });
});

describe('a period that is still running', () => {
  it('reads the top categories against the usual to date, as a change and not as a share', () => {
    render(
      <MemoryRouter>
        <TopCategories
          currency="EUR"
          colors={new Map()}
          inProgress
          total={400}
          allTo="/explore"
          linkTo={() => '/explore'}
          categories={[
            { nodeId: 'a', name: 'Vivienda', color: null, amount: 400, average: 1000, averageToDate: 500, count: 2 }
          ]}
        />
      </MemoryRouter>
    );
    // 400 spent against 500 usual to date: 20 % less.
    expect(screen.getByText(/vs usual to date/)).toHaveTextContent('−20 % vs usual to date (500,00 €)');
    expect(screen.queryByText(/of what is usual/)).not.toBeInTheDocument();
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
  const categories = [
    { nodeId: 'a', name: 'Vivienda', color: null, amount: 900, average: 857.14, averageToDate: null, count: 3 },
    { nodeId: null, name: '', color: null, amount: 50, average: null, averageToDate: null, count: 1 }
  ];

  it('links every category to the explorer and gives its change against the usual', () => {
    render(
      <MemoryRouter>
        <TopCategories
          currency="EUR"
          colors={new Map([['a', '#8b5cf6']])}
          inProgress={false}
          total={950}
          allTo="/explore"
          linkTo={(id) => `/explore?node=${id ?? 'uncategorised'}`}
          categories={categories}
        />
      </MemoryRouter>
    );
    expect(screen.getByRole('link', { name: 'Vivienda' })).toHaveAttribute('href', '/explore?node=a');
    expect(screen.getByRole('link', { name: 'Uncategorised' })).toHaveAttribute('href', '/explore?node=uncategorised');
    expect(screen.getByText(/\+5 %/)).toBeInTheDocument();
    // A category with no usual figure to compare with says nothing, instead of repeating "no data" on every row.
    expect(screen.queryByText(/No data vs usual/)).not.toBeInTheDocument();
  });

  it('shows each share of the spending, the total, and one row for what the list leaves out', () => {
    render(
      <MemoryRouter>
        <TopCategories
          currency="EUR"
          colors={new Map()}
          inProgress={false}
          total={1000}
          allTo="/explore?p=2026"
          linkTo={() => '/explore'}
          categories={categories}
        />
      </MemoryRouter>
    );
    expect(screen.getByText('1.000,00 €', { normalizer: plain })).toBeInTheDocument();
    expect(screen.getByText(/· 90 %/)).toBeInTheDocument();
    const other = screen.getByRole('link', { name: 'Other categories' });
    expect(other).toHaveAttribute('href', '/explore?p=2026');
    expect(other.closest('li')).toHaveTextContent('50,00 €');
    expect(other.closest('li')).toHaveTextContent('5 %');
  });

  it('shows a negative remainder when refunds net against the listed categories', () => {
    render(
      <MemoryRouter>
        <TopCategories
          currency="EUR"
          colors={new Map()}
          inProgress={false}
          total={850}
          allTo="/explore"
          linkTo={() => '/explore'}
          categories={[{ nodeId: 'a', name: 'Vivienda', color: null, amount: 900, average: null, averageToDate: null }]}
        />
      </MemoryRouter>
    );
    expect(screen.getByRole('link', { name: 'Other categories' }).closest('li')).toHaveTextContent('-50,00 €');
  });

  it('has no Other row when the list is everything', () => {
    render(
      <MemoryRouter>
        <TopCategories
          currency="EUR"
          colors={new Map()}
          inProgress={false}
          total={950}
          allTo="/explore"
          linkTo={() => '/explore'}
          categories={categories}
        />
      </MemoryRouter>
    );
    expect(screen.queryByRole('link', { name: 'Other categories' })).not.toBeInTheDocument();
  });

  it('ranks income by source, so payroll and dividends tell apart', () => {
    render(
      <MemoryRouter>
        <TopCategories
          kind="income"
          currency="EUR"
          colors={new Map()}
          inProgress={false}
          total={4000}
          allTo="/explore?dir=income"
          linkTo={(id) => `/explore?dir=income&node=${id}`}
          categories={[
            { nodeId: 'p', name: 'Nómina', color: null, amount: 3000, average: 3000, averageToDate: null },
            { nodeId: 'd', name: 'Dividendos', color: null, amount: 600, average: 400, averageToDate: null }
          ]}
        />
      </MemoryRouter>
    );
    expect(screen.getByRole('link', { name: 'Nómina' })).toHaveAttribute('href', '/explore?dir=income&node=p');
    expect(screen.getByText('Dividendos')).toBeInTheDocument();
    expect(screen.getByText(/\+50 %/)).toBeInTheDocument();
    // 3.000 + 600 of 4.000: 400 is left for the "other" row.
    expect(screen.getByRole('link', { name: 'Other categories' }).closest('li')).toHaveTextContent('400,00 €');
  });
});
