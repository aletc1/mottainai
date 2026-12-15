import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import type { InstrumentPage, InstrumentSummary } from '@/hooks/data/market';
import { countExplorerFilters, explorerFilterParams, readExplorerFilters } from '@/lib/explorer-filters';
import { stubApi } from '@/test/focus-fixtures';
import { renderAt } from '@/test/render';
import { ExplorerPage } from './explorer-page';

const stock = (over: Partial<InstrumentSummary> = {}): InstrumentSummary => ({
  key: 'ES0000000001',
  isin: 'ES0000000001',
  name: 'Alfa Salud',
  subtitle: null,
  assetClass: 'stock',
  etpKind: null,
  ticker: 'ALF',
  country: 'ES',
  logoUrl: null,
  derivatives: [],
  focus: { rank: 12, runId: 'r1' },
  checks: { total: { alerts: 0, warnings: 1, ok: 7, info: 0, noData: 0 }, perQuestion: {} as never },
  ...over
});

const page: InstrumentPage = {
  items: [stock(), stock({ key: 'ES0000000002', name: 'Beta', isin: null, focus: null, checks: null })],
  total: 2,
  counts: { all: 2, stock: 2, etp: 0, crypto: 0, index: 0, commodity: 0, cash: 0, other: 0 }
};

afterEach(() => vi.unstubAllGlobals());

describe('the explorer filters in the address', () => {
  it('reads what is valid and leaves out anything the server does not know', () => {
    const filters = readExplorerFilters(
      new URLSearchParams('region=Europe&sector=health&noAlerts=1&inFocus=1&noDebtAlerts=yes')
    );
    expect(filters).toEqual({
      noAlerts: true,
      noDebtAlerts: false,
      inFocus: true,
      screen: false,
      region: 'Europe',
      sector: 'health',
      industry: undefined
    });
    expect(readExplorerFilters(new URLSearchParams('region=Mars&sector=nonsense&industry=nonsense'))).toEqual({
      noAlerts: false,
      noDebtAlerts: false,
      inFocus: false,
      screen: false,
      region: undefined,
      sector: undefined,
      industry: undefined
    });
    // An industry already says its sector.
    expect(readExplorerFilters(new URLSearchParams('sector=health&industry=software')).sector).toBeUndefined();
  });

  it('counts the filters that are on and writes only those', () => {
    const filters = readExplorerFilters(new URLSearchParams('region=US&noAlerts=1'));
    expect(countExplorerFilters(filters)).toBe(2);
    expect(explorerFilterParams(filters)).toEqual({
      noAlerts: '1',
      noDebtAlerts: null,
      inFocus: null,
      screen: null,
      region: 'US',
      sector: null,
      industry: null
    });
  });
});

describe('the explorer with filters', () => {
  it('asks the server for exactly the filters of the address and shows them on', async () => {
    const calls = stubApi({ '/api/market/instruments': page });
    renderAt(<ExplorerPage />, '/market?region=Europe&industry=software&noAlerts=1&inFocus=1');

    await screen.findAllByRole('link', { name: /Alfa Salud/ });
    const request = calls.find((call) => call.startsWith('/api/market/instruments'))!;
    for (const part of ['region=Europe', 'industry=software', 'noAlerts=true', 'inFocus=true'])
      expect(request).toContain(part);
    expect(request).not.toContain('sector=');
    const group = screen.getAllByRole('group', { name: 'Filters' })[0];
    expect(within(group).getByRole('button', { name: 'In focus this week' })).toHaveAttribute('aria-pressed', 'true');
    expect(within(group).getByRole('button', { name: 'No debt alerts' })).toHaveAttribute('aria-pressed', 'false');
    expect(screen.getByText(/only apply to stocks/)).toBeInTheDocument();
  });

  it('does not say the other types drop out when only the alert filters are on: they leave what has no checks alone', async () => {
    stubApi({ '/api/market/instruments': page });
    renderAt(<ExplorerPage />, '/market?noAlerts=1');
    await screen.findAllByRole('link', { name: /Alfa Salud/ });

    expect(screen.queryByText(/only apply to stocks/)).not.toBeInTheDocument();
  });

  it('turns a filter on from its chip, and the request follows', async () => {
    const calls = stubApi({ '/api/market/instruments': page });
    renderAt(<ExplorerPage />, '/market');
    await screen.findAllByRole('link', { name: /Alfa Salud/ });

    fireEvent.click(screen.getAllByRole('button', { name: 'In focus this week' })[0]);
    await waitFor(() => expect(calls.some((call) => call.includes('inFocus=true'))).toBe(true));
  });

  it('asks for the initial screen from its chip and writes it in the address', async () => {
    const calls = stubApi({ '/api/market/instruments': page });
    renderAt(<ExplorerPage />, '/market');
    await screen.findAllByRole('link', { name: /Alfa Salud/ });

    fireEvent.click(screen.getAllByRole('button', { name: 'Meets the initial screen' })[0]);
    await waitFor(() => expect(calls.some((call) => call.includes('screen=met'))).toBe(true));
    expect(screen.getByText(/the initial screen only apply to stocks/)).toBeInTheDocument();
  });

  it('shows how many criteria of the initial screen a stock meets, in words for a screen reader', async () => {
    stubApi({
      '/api/market/instruments': {
        ...page,
        items: [
          stock({ screen: { met: 6, notMet: 1, noData: 2, notApplicable: 0 } }),
          stock({ key: 'ES0000000002', name: 'Beta', isin: null })
        ]
      }
    });
    renderAt(<ExplorerPage />, '/market');

    const alfa = await screen.findByRole('link', { name: /Alfa Salud/ });
    expect(within(alfa).getByLabelText('Initial screen: 6 met, 1 not met, 2 without data')).toHaveTextContent(
      'Initial screen · 6/9'
    );
    expect(within(screen.getByRole('link', { name: /Beta/ })).queryByText(/Initial screen/)).not.toBeInTheDocument();
  });

  it('narrows the industries to the sector chosen', async () => {
    stubApi({ '/api/market/instruments': page });
    renderAt(<ExplorerPage />, '/market?sector=health');
    await screen.findAllByRole('link', { name: /Alfa Salud/ });

    const industry = screen.getAllByLabelText('Industry')[0] as HTMLSelectElement;
    const options = [...industry.options].map((option) => option.value);
    expect(options).toContain('biotechnology');
    expect(options).not.toContain('software');
  });

  it('puts the filters in a sheet on a phone and counts how many are on', async () => {
    stubApi({ '/api/market/instruments': page });
    renderAt(<ExplorerPage />, '/market?region=US&noAlerts=1');
    await screen.findAllByRole('link', { name: /Alfa Salud/ });

    fireEvent.click(screen.getByRole('button', { name: 'Filters (2)' }));
    const sheet = screen.getByRole('dialog', { name: 'Filter the explorer' });
    expect(within(sheet).getByRole('button', { name: 'No alerts ⛔' })).toHaveAttribute('aria-pressed', 'true');
    fireEvent.click(within(sheet).getByRole('button', { name: 'Clear filters' }));
    await waitFor(() => expect(screen.getByRole('button', { name: 'Filters' })).toBeInTheDocument());
  });

  it('marks a stock in this week’s list with its place and shows its checks, and leaves the others alone', async () => {
    stubApi({ '/api/market/instruments': page });
    renderAt(<ExplorerPage />, '/market');

    const alfa = await screen.findByRole('link', { name: /Alfa Salud/ });
    expect(within(alfa).getByText('In focus · #12')).toBeInTheDocument();
    expect(within(alfa).getByRole('img', { name: '0 alerts, 1 warning, 7 fine' })).toBeInTheDocument();
    const beta = screen.getByRole('link', { name: /Beta/ });
    expect(within(beta).queryByText(/In focus/)).not.toBeInTheDocument();
    expect(within(beta).queryByRole('img')).not.toBeInTheDocument();
  });

  it('shows the two sections of the market area', async () => {
    stubApi({ '/api/market/instruments': page });
    renderAt(<ExplorerPage />, '/market');

    const tabs = await screen.findByRole('navigation', { name: 'Market sections' });
    expect(within(tabs).getByRole('link', { name: 'Explore' })).toHaveAttribute('href', '/market');
    expect(within(tabs).getByRole('link', { name: 'In focus' })).toHaveAttribute('href', '/market/focus');
  });
});
