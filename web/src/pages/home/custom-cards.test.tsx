import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { resetCsrfToken } from '@/lib/api';
import { renderAt } from '@/test/render';
import { CustomCards } from './custom-cards';

const CAT = '11111111-1111-4111-8111-111111111111';
const TAG = '22222222-2222-4222-8222-222222222222';

const node = (id: string, name: string) => ({
  id,
  parentId: null,
  name,
  path: name,
  depth: 1,
  key: null,
  kind: 'Expense',
  nature: null,
  effectiveNature: null,
  color: null,
  isActive: true,
  isProtected: false,
  transactionCount: 1,
  bookedTotals: []
});

const card = {
  id: '33333333-3333-4333-8333-333333333333',
  title: 'Vivienda en alquiler',
  position: 0,
  showAllTime: true,
  overlapCount: 2,
  allTimeOverlapCount: 0,
  totals: [{ currency: 'EUR', total: 1500, count: 5 }],
  allTimeTotals: [{ currency: 'EUR', total: -7000, count: 40 }],
  rows: [
    {
      id: 'r1',
      label: 'Hipoteca',
      categoryId: CAT,
      categoryPath: 'Vivienda',
      tagId: null,
      tagPath: null,
      sign: 'net',
      totals: [{ currency: 'EUR', total: -900, count: 3 }],
      allTimeTotals: [{ currency: 'EUR', total: -9000, count: 30 }]
    },
    {
      id: 'r2',
      label: 'Alquiler cobrado',
      categoryId: null,
      categoryPath: null,
      tagId: TAG,
      tagPath: 'Casa',
      sign: 'credit',
      totals: [{ currency: 'EUR', total: 2400, count: 2 }],
      allTimeTotals: [{ currency: 'EUR', total: 2000, count: 10 }]
    }
  ]
};

interface Call {
  method: string;
  path: string;
  body: unknown;
}

function stubApi(cards: unknown[]) {
  const calls: Call[] = [];
  vi.stubGlobal(
    'fetch',
    vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
      const path = String(input);
      const method = init?.method ?? 'GET';
      calls.push({ method, path, body: init?.body ? JSON.parse(String(init.body)) : undefined });
      const json = (value: unknown, status = 200) =>
        new Response(JSON.stringify(value), { status, headers: { 'content-type': 'application/json' } });
      if (path.startsWith('/auth/csrf')) return json({ token: 't' });
      if (path.startsWith('/api/dashboard/cards') && method === 'GET')
        return json({ from: '2026-03-01', to: '2026-03-31', cards });
      if (path.startsWith('/api/dashboard/cards')) return json({ id: 'new' });
      if (path.startsWith('/api/categories')) return json([node(CAT, 'Vivienda')]);
      if (path.startsWith('/api/tags')) return json([node(TAG, 'Casa')]);
      return json({}, 404);
    })
  );
  return calls;
}

afterEach(() => {
  vi.unstubAllGlobals();
  resetCsrfToken();
});

describe('CustomCards', () => {
  it('shows each card with its rows, a total, a note on overlap, and a link to the movements behind a row', async () => {
    stubApi([card]);
    renderAt(<CustomCards />, '/?p=2026-03');

    expect(await screen.findByText('Vivienda en alquiler')).toBeInTheDocument();
    const mortgage = screen.getByRole('link', { name: 'Hipoteca' });
    expect(mortgage.getAttribute('href')).toContain(`categoryId=${CAT}`);
    expect(mortgage.getAttribute('href')).toContain('from=2026-03-01');
    const rent = screen.getByRole('link', { name: /Alquiler cobrado/ });
    expect(rent.getAttribute('href')).toContain(`tagId=${TAG}`);
    expect(rent.getAttribute('href')).toContain('sign=credit');
    expect(rent).toHaveTextContent('(money in)');
    const total = screen.getByText('Total').closest('tr') as HTMLElement;
    expect(total).toHaveTextContent('1.500,00');
    expect(total).toHaveTextContent('-7.000,00');
    expect(screen.getByText(/2 movements are counted in more than one row/)).toBeInTheDocument();
  });

  it('colours money in green and money out red, and shows the whole history in its own column', async () => {
    stubApi([card]);
    renderAt(<CustomCards />, '/?p=2026-03');
    await screen.findByText('Vivienda en alquiler');

    const mortgage = screen.getByRole('link', { name: 'Hipoteca' }).closest('tr') as HTMLElement;
    const [period, allTime] = within(mortgage).getAllByRole('cell');
    expect(period).toHaveTextContent('-900,00');
    expect(period.className).toContain('text-destructive');
    expect(allTime).toHaveTextContent('-9.000,00');
    expect(allTime.className).toContain('text-destructive');
    const rent = screen.getByRole('link', { name: /Alquiler cobrado/ }).closest('tr') as HTMLElement;
    expect(within(rent).getAllByRole('cell')[0].className).toContain('text-emerald');
    expect(screen.getByRole('columnheader', { name: 'All time' })).toBeInTheDocument();
  });

  it('hides the all-time column when the card opted out', async () => {
    stubApi([
      { ...card, showAllTime: false, allTimeTotals: [], rows: card.rows.map((r) => ({ ...r, allTimeTotals: [] })) }
    ]);
    renderAt(<CustomCards />, '/?p=2026-03');
    await screen.findByText('Vivienda en alquiler');

    expect(screen.queryByRole('columnheader', { name: 'All time' })).not.toBeInTheDocument();
    expect(screen.getByRole('columnheader', { name: 'This period' })).toBeInTheDocument();
  });

  it('invites a person to add a first card', async () => {
    stubApi([]);
    renderAt(<CustomCards />, '/?p=2026-03');

    expect(await screen.findByText(/Follow what matters to you/)).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Add a card' })).toBeInTheDocument();
  });

  it('creates a card from the editor: a title and a row with a category', async () => {
    const calls = stubApi([]);
    renderAt(<CustomCards />, '/?p=2026-03');
    await screen.findByText(/Follow what matters to you/);

    fireEvent.click(screen.getByRole('button', { name: 'Add a card' }));
    const dialog = await screen.findByRole('dialog', { name: 'New card' });
    const save = within(dialog).getByRole('button', { name: 'Save' });
    expect(save).toBeDisabled(); // nothing to save yet

    fireEvent.change(within(dialog).getByLabelText('Title'), { target: { value: 'Mi casa' } });
    fireEvent.change(within(dialog).getByLabelText('Label'), { target: { value: 'Hipoteca' } });
    await within(dialog).findByRole('option', { name: 'Vivienda' });
    fireEvent.change(within(dialog).getByLabelText('Category'), { target: { value: CAT } });
    fireEvent.change(within(dialog).getByLabelText('Counts'), { target: { value: 'debit' } });
    expect(save).toBeEnabled();
    fireEvent.click(save);

    await waitFor(() => expect(calls.some((c) => c.method === 'POST')).toBe(true));
    const post = calls.find((c) => c.method === 'POST')!;
    expect(post.path).toBe('/api/dashboard/cards');
    expect(post.body).toEqual({
      title: 'Mi casa',
      showAllTime: true,
      rows: [{ label: 'Hipoteca', categoryId: CAT, tagId: null, sign: 'debit' }]
    });
  });

  it('asks twice before deleting a card', async () => {
    const calls = stubApi([card]);
    renderAt(<CustomCards />, '/?p=2026-03');
    fireEvent.click(await screen.findByRole('button', { name: 'Edit the card Vivienda en alquiler' }));
    const dialog = await screen.findByRole('dialog', { name: 'Edit card' });

    fireEvent.click(within(dialog).getByRole('button', { name: 'Delete this card' }));
    expect(calls.some((c) => c.method === 'DELETE')).toBe(false);
    expect(within(dialog).getByText(/movements are not touched/)).toBeInTheDocument();
    fireEvent.click(within(dialog).getByRole('button', { name: 'Yes, delete it' }));

    await waitFor(() => expect(calls.some((c) => c.method === 'DELETE')).toBe(true));
    expect(calls.find((c) => c.method === 'DELETE')!.path).toBe(`/api/dashboard/cards/${card.id}`);
  });
});
