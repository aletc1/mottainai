import { screen } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { mockApi, renderAt } from '@/test/render';
import { TreesPage } from './trees-page';

const node = (over: object) => ({
  id: '11111111-1111-4111-8111-111111111111',
  parentId: null,
  name: 'Supermercado',
  path: 'Supermercado',
  depth: 1,
  key: null,
  kind: 'Expense',
  nature: null,
  effectiveNature: null,
  color: null,
  isActive: true,
  isProtected: false,
  transactionCount: 0,
  bookedTotals: [],
  ...over
});

afterEach(() => vi.unstubAllGlobals());

describe('TreesPage', () => {
  it('shows what a node’s own movements add up to next to their count, one figure per currency', async () => {
    mockApi({
      '/api/categories': [
        node({
          transactionCount: 4,
          bookedTotals: [
            { currency: 'DKK', total: -700, count: 1 },
            { currency: 'EUR', total: -70.5, count: 2 }
          ]
        }),
        node({ id: '22222222-2222-4222-8222-222222222222', name: 'Vivienda', path: 'Vivienda' })
      ]
    });
    renderAt(<TreesPage kind="categories" />, '/categories');

    const row = (await screen.findByText('Supermercado')).closest('li') as HTMLElement;
    expect(row).toHaveTextContent('4 movements');
    expect(row.textContent!.replace(/\s/g, ' ')).toContain('-700,00 DKK · -70,50 €');
    // A node with nothing booked directly on it shows no total.
    expect((screen.getByText('Vivienda').closest('li') as HTMLElement).textContent).not.toMatch(/€|DKK/);
  });
});
