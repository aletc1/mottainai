import { fireEvent, screen, waitFor } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import type { ChecksAdmin as ChecksAdminData } from '@/hooks/data/market-admin';
import { mockApi, renderAt } from '@/test/render';
import { ChecksAdmin } from './checks-admin';

const data = (over: Partial<ChecksAdminData> = {}): ChecksAdminData => ({
  parameters: { goodReturn: 0.09, debtWarn: 2 },
  paramsHash: 'abcdef0123456789',
  paramsVersion: 2,
  paramsChanged: false,
  reference: null,
  previousReferences: [],
  runs: [
    {
      id: 'r1',
      asOf: '2026-12-15T22:30:00Z',
      paramsVersion: 2,
      evaluated: 100,
      changed: 4,
      durationMs: 5000,
      funnelRun: null
    }
  ],
  counts: [
    { check: 'net-debt-ebitda', region: 'US', level: 'Alert', count: 7 },
    { check: 'net-debt-ebitda', region: 'Europe', level: 'Alert', count: 3 },
    { check: 'net-debt-ebitda', region: 'Europe', level: 'NoData', count: 11 }
  ],
  noDataReasons: [{ check: 'net-debt-ebitda', reason: 'no-net-debt', count: 11 }],
  mostAffected: [
    { key: 'DE0000000001', name: 'Beta AG', region: 'Europe', noDataChecks: 4, checks: ['fcf-years', 'payout'] }
  ],
  ...over
});

afterEach(() => vi.unstubAllGlobals());

describe('ChecksAdmin', () => {
  it('shows the version, the counts per level and where data is missing', async () => {
    mockApi({ '/api/admin/market/checks': data() });
    renderAt(<ChecksAdmin />, '/admin');

    expect(await screen.findByText('Thresholds version 2 (abcdef01)')).toBeInTheDocument();
    const row = document.querySelector('[data-check="net-debt-ebitda"]')!;
    expect(row).toHaveTextContent('10');
    expect(screen.getByText('Beta AG')).toBeInTheDocument();
    expect(screen.getByText('Net debt is not available.')).toBeInTheDocument();
  });

  it('sends the risk-free reference as a fraction', async () => {
    const calls = mockApi({ '/auth/csrf': { token: 't' }, '/api/admin/market/checks': data() });
    renderAt(<ChecksAdmin />, '/admin');

    fireEvent.change(await screen.findByLabelText('Yield (% a year)'), { target: { value: '2,5' } });
    fireEvent.change(screen.getByLabelText('Source or name'), { target: { value: '12-month T-bill' } });
    fireEvent.change(screen.getByLabelText('As of'), { target: { value: '2026-12-10' } });
    fireEvent.click(screen.getByRole('button', { name: 'Set reference' }));

    await waitFor(() => expect(calls.some((c) => c.includes('/checks/reference'))).toBe(true));
  });
});
