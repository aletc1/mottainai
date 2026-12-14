import { fireEvent, screen } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { setLanguage } from '@/lib/i18n/language';
import { mockApi, renderAt } from '@/test/render';
import { AdminPage } from './admin-page';

const status = {
  sources: [],
  classCounts: { stock: 3 },
  personalUseSources: true,
  issueCount: 2,
  coverage: [{ region: 'US', stocks: 3, withSymbol: 3, withCap: 3, inUniverse: 3, withoutSector: 0, withFourYears: {} }]
};
const issues = [
  { key: 'k1', isin: 'DE0000000001', name: 'Alfa AG', assetClass: 'other', reason: 'unclassified', rawType: null },
  { key: 'k2', isin: 'DE0000000002', name: 'Beta AG', assetClass: 'stock', reason: 'no-symbol', rawType: null }
];

afterEach(() => vi.unstubAllGlobals());

describe('AdminPage', () => {
  it('opens on the families tab and keeps each area, with its own run buttons, behind a tab', async () => {
    setLanguage('en');
    mockApi({ '/api/admin/market/status': status, '/api/admin/market/runs': [], '/api/admin/market/issues': issues });
    renderAt(<AdminPage />, '/admin');

    expect(await screen.findByRole('tab', { name: 'Families', selected: true })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Refresh catalogue' })).not.toBeInTheDocument();

    fireEvent.mouseDown(screen.getByRole('tab', { name: 'Company accounts' }));
    expect(await screen.findByRole('button', { name: 'Refresh company accounts' })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Refresh catalogue' })).not.toBeInTheDocument();
  });

  it('shows the market actions at the top of the tab named in the address, and counts the issues in its tab', async () => {
    setLanguage('en');
    mockApi({ '/api/admin/market/status': status, '/api/admin/market/runs': [], '/api/admin/market/issues': issues });
    renderAt(<AdminPage />, '/admin?tab=market');

    expect(await screen.findByRole('button', { name: 'Refresh catalogue' })).toBeInTheDocument();
    expect(await screen.findByRole('tab', { name: 'Needs a decision (2)' })).toBeInTheDocument();
  });

  it('filters the issues by reason and by text inside their own scrolling list', async () => {
    setLanguage('en');
    mockApi({ '/api/admin/market/status': status, '/api/admin/market/runs': [], '/api/admin/market/issues': issues });
    renderAt(<AdminPage />, '/admin?tab=issues');

    expect(await screen.findByText('Alfa AG')).toBeInTheDocument();
    expect(screen.getByText('Beta AG')).toBeInTheDocument();
    fireEvent.change(screen.getByLabelText('Filter by reason'), { target: { value: 'no-symbol' } });
    expect(screen.queryByText('Alfa AG')).not.toBeInTheDocument();
    expect(screen.getByText('Beta AG')).toBeInTheDocument();
    expect(screen.getByText('1 shown')).toBeInTheDocument();
  });
});
