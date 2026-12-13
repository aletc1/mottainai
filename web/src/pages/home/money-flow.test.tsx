import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router';
import { describe, expect, it } from 'vitest';
import type { CurrencyMoneyFlow } from '@/hooks/data/dashboard';
import { MoneyFlow } from './money-flow';

const plain = (text: string | null) => (text ?? '').replace(/\s/g, ' ');

const flow: CurrencyMoneyFlow = {
  currency: 'EUR',
  pending: { count: 0, net: 0 },
  lines: [
    { kind: 'Income', nodeId: null, name: null, amount: 3000, count: 0 },
    { kind: 'Spending', nodeId: null, name: null, amount: -1200, count: 0 },
    { kind: 'Net', nodeId: null, name: null, amount: 1800, count: 0 },
    {
      kind: 'Saving',
      nodeId: '11111111-1111-1111-1111-111111111111',
      name: 'Inversión inmobiliaria',
      amount: -1000,
      count: 14
    },
    {
      kind: 'Transfer',
      nodeId: '22222222-2222-2222-2222-222222222222',
      name: 'Préstamo bancario',
      amount: 700,
      count: 3
    },
    { kind: 'OwnAccounts', nodeId: null, name: null, amount: 0, count: 0 },
    { kind: 'Change', nodeId: null, name: null, amount: 1500, count: 0 }
  ]
};

const renderFlow = (value = flow) =>
  render(
    <QueryClientProvider client={new QueryClient()}>
      <MemoryRouter initialEntries={['/?p=2025']}>
        <MoneyFlow flow={value} />
      </MemoryRouter>
    </QueryClientProvider>
  );

describe('MoneyFlow', () => {
  it('names the steps and ends in the change in cash, in a table of the same numbers', () => {
    renderFlow();
    const table = screen.getByRole('table');
    const rows = within(table).getAllByRole('row').slice(1);
    expect(rows).toHaveLength(7);
    expect(rows[2]).toHaveTextContent('= Income minus spending');
    expect(rows[2]).toHaveTextContent('before savings, investments and loans');
    expect(rows[6]).toHaveTextContent('= Change in cash');
    expect(within(rows[6]).getByText('+1.500,00 €', { normalizer: plain })).toBeInTheDocument();
    expect(within(rows[3]).getByText('-1.000,00 €', { normalizer: plain })).toBeInTheDocument();
  });

  it('links a savings or loan step to the movements behind it, for the period in force', () => {
    renderFlow();
    const link = screen.getByRole('link', { name: 'Inversión inmobiliaria' });
    expect(link.getAttribute('href')).toContain('/transactions?');
    expect(link.getAttribute('href')).toContain('categoryId=11111111-1111-1111-1111-111111111111');
    expect(link.getAttribute('href')).toContain('from=2025-01-01');
    expect(screen.getByRole('link', { name: 'Préstamo bancario' })).toBeInTheDocument();
  });

  it('says in a sentence what the chart shows', () => {
    renderFlow();
    expect(screen.getByRole('figure')).toHaveAccessibleDescription(/was 1\.800,00\s€.*cash changed by 1\.500,00\s€/s);
  });

  it('explains money left between the own accounts only when there is some', () => {
    renderFlow();
    expect(screen.queryByText(/not connected/)).not.toBeInTheDocument();
    const withLeftover = {
      ...flow,
      lines: flow.lines.map((l) => (l.kind === 'OwnAccounts' ? { ...l, amount: -600, count: 12 } : l))
    };
    renderFlow(withLeftover);
    expect(screen.getByText(/not connected/)).toBeInTheDocument();
  });
});
