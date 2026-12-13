import { fireEvent, screen, within } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import type { EvolutionBucket } from '@/hooks/data/classification';
import { mockApi, renderAt } from '@/test/render';
import { NodePage } from './node-page';

const HK = '11111111-1111-4111-8111-111111111111';
const SAL = '22222222-2222-4222-8222-222222222222';
const TAX = '33333333-3333-4333-8333-333333333333';

const tree = [
  {
    id: HK,
    parentId: null,
    name: 'Housekeeping',
    path: 'Housekeeping',
    depth: 1,
    key: null,
    kind: 'Expense',
    nature: null,
    effectiveNature: null,
    color: null,
    isActive: true,
    isProtected: false,
    transactionCount: 6,
    bookedTotals: []
  },
  {
    id: SAL,
    parentId: HK,
    name: 'Salary',
    path: 'Housekeeping/Salary',
    depth: 2,
    key: null,
    kind: 'Expense',
    nature: null,
    effectiveNature: null,
    color: null,
    isActive: true,
    isProtected: false,
    transactionCount: 3,
    bookedTotals: []
  },
  {
    id: TAX,
    parentId: HK,
    name: 'Taxes',
    path: 'Housekeeping/Taxes',
    depth: 2,
    key: null,
    kind: 'Expense',
    nature: null,
    effectiveNature: null,
    color: null,
    isActive: true,
    isProtected: false,
    transactionCount: 3,
    bookedTotals: []
  }
];

const year = (y: number, salary: number, taxes: number, partial = false): EvolutionBucket => ({
  period: String(y),
  start: `${y}-01-01`,
  end: `${y}-12-31`,
  partial,
  totals: [{ currency: 'EUR', total: salary + taxes, count: 2 }],
  breakdown: [
    {
      nodeId: SAL,
      name: 'Salary',
      path: 'Housekeeping/Salary',
      role: 'Child',
      totals: [{ currency: 'EUR', total: salary, count: 1 }]
    },
    {
      nodeId: TAX,
      name: 'Taxes',
      path: 'Housekeeping/Taxes',
      role: 'Child',
      totals: [{ currency: 'EUR', total: taxes, count: 1 }]
    },
    { nodeId: HK, name: 'Housekeeping', path: 'Housekeeping', role: 'Self', totals: [] }
  ]
});

const evolution = {
  kind: 'Category',
  nodeId: HK,
  path: 'Housekeeping',
  granularity: 'year',
  childrenOverlap: false,
  buckets: [year(2024, -7800, -1800), year(2025, -8112, -1872), year(2026, -4000, -900, true)]
};

const summary = {
  kind: 'Category',
  nodeId: HK,
  path: 'Housekeeping',
  totals: [{ currency: 'EUR', total: -1000, count: 2 }],
  breakdown: [
    {
      nodeId: SAL,
      name: 'Salary',
      path: 'Housekeeping/Salary',
      role: 'Child',
      totals: [{ currency: 'EUR', total: -800, count: 1 }]
    },
    {
      nodeId: TAX,
      name: 'Taxes',
      path: 'Housekeeping/Taxes',
      role: 'Child',
      totals: [{ currency: 'EUR', total: -200, count: 1 }]
    }
  ],
  pending: [],
  childrenOverlap: false,
  overlapCount: 0
};

const plain = (text: string | null) => (text ?? '').replace(/\s/g, ' ');

afterEach(() => vi.unstubAllGlobals());

function open(address = `/categories/${HK}?p=2026-03&g=year`) {
  return renderAt(<NodePage kind="categories" />, address, '/categories/:id');
}

describe('NodePage', () => {
  it('splits Housekeeping by year into Salary and Taxes, money out shown positive, and the parts add up', async () => {
    mockApi({
      '/api/classification/evolution': evolution,
      '/api/classification/summary': summary,
      '/api/categories': tree,
      '/api/tags': []
    });
    open();

    const table = await screen.findByRole('table', { name: /Housekeeping by year/ });
    const headers = within(table)
      .getAllByRole('columnheader')
      .map((h) => h.textContent);
    expect(headers).toEqual(['Year', 'Total', 'vs previous year', 'Salary', 'Taxes', 'Movements']);

    const row2025 = within(table).getByRole('rowheader', { name: '2025' }).closest('tr') as HTMLElement;
    const cells = within(row2025)
      .getAllByRole('cell')
      .map((c) => plain(c.textContent));
    expect(cells.slice(0, 4)).toEqual(['9.984,00 €', '+4 %', '8.112,00 €', '1.872,00 €']);
  });

  it('flags the partial year and does not compare it', async () => {
    mockApi({
      '/api/classification/evolution': evolution,
      '/api/classification/summary': summary,
      '/api/categories': tree,
      '/api/tags': []
    });
    open();

    const table = await screen.findByRole('table', { name: /Housekeeping by year/ });
    const row2026 = within(table).getByRole('rowheader', { name: /2026/ }).closest('tr') as HTMLElement;
    expect(within(row2026).getByText('*')).toHaveAttribute('title', expect.stringContaining('Partial'));
    expect(within(row2026).getAllByRole('cell')[1]).toHaveTextContent('—');
  });

  it('names the figure and describes it in a sentence', async () => {
    mockApi({
      '/api/classification/evolution': evolution,
      '/api/classification/summary': summary,
      '/api/categories': tree,
      '/api/tags': []
    });
    open();

    const figure = await screen.findByRole('figure', { name: 'Housekeeping by year' });
    expect(figure).toHaveAccessibleDescription(/2025/);
  });

  it('links each row to the movements behind it, booked only', async () => {
    mockApi({
      '/api/classification/evolution': evolution,
      '/api/classification/summary': summary,
      '/api/categories': tree,
      '/api/tags': []
    });
    open();

    const table = await screen.findByRole('table', { name: /Housekeeping by year/ });
    const row = within(table).getByRole('rowheader', { name: '2024' }).closest('tr') as HTMLElement;
    const href = within(row).getByRole('link', { name: 'See' }).getAttribute('href')!;
    const query = new URLSearchParams(href.split('?')[1]);
    expect([query.get('categoryId'), query.get('from'), query.get('to'), query.get('status')]).toEqual([
      HK,
      '2024-01-01',
      '2024-12-31',
      'Booked'
    ]);
  });

  it('asks for monthly buckets over a bounded range when switched to months, with the holder', async () => {
    const calls = mockApi({
      '/api/classification/evolution': { ...evolution, granularity: 'month', buckets: [] },
      '/api/classification/summary': summary,
      '/api/categories': tree,
      '/api/tags': []
    });
    open(`/categories/${HK}?p=2026-03&h=joint&g=month`);

    await screen.findByText(/No booked movements/);
    const request = calls.find((c) => c.startsWith('/api/classification/evolution'))!;
    expect(request).toContain('granularity=month');
    expect(request).toContain('joint=true');
    expect(request).toContain('from=');
  });

  it('shows the months unless the address asks for years', async () => {
    const calls = mockApi({
      '/api/classification/evolution': { ...evolution, granularity: 'month', buckets: [] },
      '/api/classification/summary': summary,
      '/api/categories': tree,
      '/api/tags': []
    });
    open(`/categories/${HK}?p=2026-03`);

    await screen.findByText(/No booked movements/);
    expect(calls.find((c) => c.startsWith('/api/classification/evolution'))).toContain('granularity=month');
    expect(screen.getByRole('button', { name: 'By month' })).toHaveAttribute('aria-pressed', 'true');
  });

  it('finds another node from the search box', async () => {
    mockApi({
      '/api/classification/evolution': evolution,
      '/api/classification/summary': summary,
      '/api/categories': tree,
      '/api/tags': []
    });
    open();

    await screen.findByRole('table', { name: /Housekeeping by year/ });
    fireEvent.change(screen.getByLabelText('Find a category or tag'), { target: { value: 'tax' } });
    const link = await screen.findByRole('link', { name: /Housekeeping\/Taxes/ });
    expect(link.getAttribute('href')).toBe(`/categories/${TAX}?p=2026-03`);
  });

  it('shows page-not-found for a route parameter that is not an id', () => {
    mockApi({});
    open('/categories/not-an-id');
    expect(screen.queryByRole('table')).not.toBeInTheDocument();
  });
});
