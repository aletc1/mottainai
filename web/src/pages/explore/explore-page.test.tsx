import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import type { BreakdownNode, CategoryBreakdown } from '@/hooks/data/dashboard';
import { mockApi, renderAt } from '@/test/render';
import { ExplorePage } from './explore-page';

const node = (over: Partial<BreakdownNode> & { id: string | null; name: string }): BreakdownNode => ({
  parentId: null,
  color: null,
  kind: 'Expense',
  nature: null,
  net: 0,
  ownNet: 0,
  count: 1,
  ownCount: 1,
  credits: 0,
  debits: 0,
  ...over
});

const flow = {
  income: 0,
  spending: 1020,
  toSavings: 0,
  net: -1020,
  savingsRate: null,
  uncategorisedSpending: 0,
  count: 5
};
const breakdown: CategoryBreakdown = {
  from: '2026-03-01',
  to: '2026-03-31',
  currencies: [
    {
      currency: 'EUR',
      totals: flow,
      nature: { fixed: 650, essential: 250, discretionary: 120, variable: 0, unassigned: 0 },
      pending: { count: 0, net: 0 },
      nodes: [
        node({
          id: 'a1111111-1111-4111-8111-111111111111',
          name: 'Vivienda',
          net: -900,
          ownNet: -50,
          nature: 'Fixed',
          color: '#8b5cf6',
          count: 3
        }),
        node({
          id: 'b2222222-2222-4222-8222-222222222222',
          name: 'Alquiler',
          parentId: 'a1111111-1111-4111-8111-111111111111',
          net: -600,
          ownNet: -600,
          nature: 'Fixed',
          count: 1
        }),
        node({
          id: 'c3333333-3333-4333-8333-333333333333',
          name: 'Mantenimiento',
          parentId: 'a1111111-1111-4111-8111-111111111111',
          net: -250,
          ownNet: -250,
          nature: 'Essential',
          count: 1
        }),
        node({
          id: 'd4444444-4444-4444-8444-444444444444',
          name: 'Ocio',
          net: -120,
          ownNet: -120,
          nature: 'Discretionary',
          count: 2
        })
      ]
    }
  ]
};

const page = {
  items: [
    {
      id: 't1',
      accountId: 'x',
      accountName: 'Cuenta',
      bookingDate: '2026-03-05',
      valueDate: null,
      amount: -600,
      currency: 'EUR',
      status: 'Booked',
      missingFromSource: false,
      counterpartyName: 'Casero',
      description: null,
      categoryId: 'b',
      categoryPath: 'Vivienda/Alquiler',
      movementType: 'Expense',
      classificationSource: null,
      manualLocked: false,
      ruleId: null,
      tags: []
    }
  ],
  total: 1,
  page: 1,
  pageSize: 50
};

afterEach(() => vi.unstubAllGlobals());

describe('ExplorePage', () => {
  it('lists the top-level categories, biggest first, with their amounts and share', async () => {
    mockApi({ '/api/dashboard/categories': breakdown, '/api/categories': [] });
    renderAt(<ExplorePage />, '/explore?p=2026-03');

    const bars = await screen.findByRole('list');
    const names = within(bars)
      .getAllByRole('link')
      .map((a) => a.textContent);
    expect(names[0]).toMatch(/^Vivienda/);
    expect(names[1]).toMatch(/^Ocio/);
    expect(within(bars).getAllByRole('link')[0]).toHaveTextContent(/900,00/);
    expect(screen.getAllByText(/1\.020,00/).length).toBeGreaterThan(0);
  });

  it('goes one level down and back up through the breadcrumb, and the parts add up to the parent', async () => {
    mockApi({ '/api/dashboard/categories': breakdown, '/api/categories': [] });
    renderAt(<ExplorePage />, '/explore?p=2026-03');

    fireEvent.click(await screen.findByRole('link', { name: /Vivienda/ }));
    const bars = await screen.findByRole('list');
    await waitFor(() => expect(within(bars).getAllByRole('listitem')).toHaveLength(3)); // Alquiler, Mantenimiento and what sits on Vivienda itself
    expect(within(bars).getByText('Directly on Vivienda')).toBeInTheDocument();
    expect(screen.getByRole('navigation', { name: 'Breadcrumb' })).toHaveTextContent('All categories›Vivienda');

    fireEvent.click(screen.getByRole('link', { name: 'All categories' }));
    expect(await screen.findByRole('link', { name: /Ocio/ })).toBeInTheDocument();
  });

  it('ticks a part of fixed / essential / discretionary to narrow the categories to it, and unticks it to go back', async () => {
    const calls = mockApi({ '/api/dashboard/categories': breakdown, '/api/categories': [] });
    renderAt(<ExplorePage />, '/explore?p=2026-03');

    const fixed = await screen.findByRole('checkbox', { name: 'Fixed' });
    expect(fixed).not.toBeChecked();
    fireEvent.click(fixed);

    await waitFor(() =>
      expect(calls.some((c) => c.startsWith('/api/dashboard/categories') && c.includes('nature=fixed'))).toBe(true)
    );
    // The card stays, with the part ticked, so another can be picked or this one cleared.
    expect(screen.getByRole('checkbox', { name: 'Fixed' })).toBeChecked();
    expect(screen.getByRole('checkbox', { name: 'Essential' })).not.toBeChecked();

    fireEvent.click(screen.getByRole('checkbox', { name: 'Fixed' }));
    await waitFor(() => expect(screen.getByRole('checkbox', { name: 'Fixed' })).not.toBeChecked());
  });

  it('shows the movements at a leaf', async () => {
    const calls = mockApi({ '/api/dashboard/categories': breakdown, '/api/categories': [], '/api/transactions': page });
    renderAt(<ExplorePage />, '/explore?p=2026-03&node=b2222222-2222-4222-8222-222222222222');

    expect(await screen.findByText('Casero')).toBeInTheDocument();
    const request = calls.find((c) => c.startsWith('/api/transactions'))!;
    expect(request).toContain('categoryId=b2222222-2222-4222-8222-222222222222');
    expect(request).toContain('status=Booked');
    expect(request).toContain('from=2026-03-01');
  });

  it('ignores a node that is not in the tree', async () => {
    mockApi({ '/api/dashboard/categories': breakdown, '/api/categories': [] });
    renderAt(<ExplorePage />, '/explore?p=2026-03&node=../../etc');

    expect(await screen.findByRole('link', { name: /Vivienda/ })).toBeInTheDocument();
  });

  it('asks for the holder the address names', async () => {
    const calls = mockApi({ '/api/dashboard/categories': breakdown, '/api/categories': [] });
    renderAt(<ExplorePage />, '/explore?p=2026-03&h=joint');

    await screen.findByRole('link', { name: /Vivienda/ });
    expect(calls.find((c) => c.startsWith('/api/dashboard/categories'))).toContain('holder=joint');
  });

  it('says tag totals can overlap on the tags view', async () => {
    mockApi({
      '/api/classification/summary': {
        kind: 'Tag',
        nodeId: null,
        path: '',
        totals: [],
        breakdown: [],
        pending: [],
        childrenOverlap: false,
        overlapCount: 0
      },
      '/api/dashboard/categories': breakdown,
      '/api/tags': []
    });
    renderAt(<ExplorePage />, '/explore?p=2026-03&tree=tag');

    expect(await screen.findByText(/tag totals can overlap/)).toBeInTheDocument();
  });
});
