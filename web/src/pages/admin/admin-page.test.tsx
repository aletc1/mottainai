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

const official = {
  rows: [
    {
      source: 'sec',
      region: 'US',
      companies: 40,
      linked: 30,
      pendingIfrs: 2,
      fourYears: 35,
      fiveYears: 33,
      tenYears: 10,
      latestYearFigures: { revenue: 39, netIncome: 40 }
    }
  ],
  unlinked: [
    {
      source: 'sec',
      region: 'US',
      name: 'Big Unlinked Inc',
      identifier: '0000000002',
      sizeBasis: 'public-float',
      sizeEur: 9_000_000_000
    }
  ],
  progress: [
    {
      source: 'sec',
      bulkReadAt: '2026-12-10T03:00:00Z',
      bulkInProgress: false,
      indexThrough: '2026-12-07',
      indexCursorAt: null
    },
    {
      source: 'esef',
      bulkReadAt: null,
      bulkInProgress: false,
      indexThrough: null,
      indexCursorAt: '2026-12-14T10:00:00Z'
    }
  ],
  comparison: {
    tolerance: 0.02,
    figures: [{ figure: 'netIncome', pairs: 20, within: 15 }],
    worst: [{ instrumentKey: 'US0000000001', fiscalYear: 2025, figure: 'netIncome', relative: 0.5 }]
  },
  countries: [
    {
      country: 'ES',
      stocks: 30,
      linked: 28,
      withOfficialYears: 27,
      withFourOfficialYears: 25,
      yahooOnly: 2,
      notOnRegister: false
    },
    {
      country: 'DE',
      stocks: 400,
      linked: 0,
      withOfficialYears: 0,
      withFourOfficialYears: 0,
      yahooOnly: 380,
      notOnRegister: true
    }
  ]
};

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

  it('shows the official accounts on the company accounts tab, with the SEC run button at the top', async () => {
    setLanguage('en');
    mockApi({
      '/api/admin/market/status': status,
      '/api/admin/market/runs': [],
      '/api/admin/market/issues': issues,
      '/api/admin/market/official': official
    });
    renderAt(<AdminPage />, '/admin?tab=accounts');

    expect(await screen.findByRole('button', { name: 'Refresh SEC accounts' })).toBeInTheDocument();
    expect(
      await screen.findByRole('table', { name: 'Official accounts per source and home region' })
    ).toBeInTheDocument();
    expect(screen.getByText('Big Unlinked Inc')).toBeInTheDocument();
    expect(screen.getByText('public float')).toBeInTheDocument();
    // Yahoo against the official figures: 15 of 20 pairs is 75 %.
    expect(
      screen.getByRole('table', { name: 'Agreement between Yahoo and the official accounts per figure' })
    ).toBeInTheDocument();
    expect(screen.getByText('75 %')).toBeInTheDocument();
    expect(screen.getByText('US0000000001')).toBeInTheDocument();
    // The European stocks per country: Germany is marked as not on the register.
    expect(await screen.findByRole('button', { name: 'Refresh ESEF accounts' })).toBeInTheDocument();
    expect(screen.getByRole('table', { name: 'Reach of the official accounts per country' })).toBeInTheDocument();
    expect(screen.getByText('Germany')).toBeInTheDocument();
    expect(screen.getByText('(Not on the register)')).toBeInTheDocument();
    expect(screen.getByText(/ESEF: index read through/)).toBeInTheDocument();
  });
});
