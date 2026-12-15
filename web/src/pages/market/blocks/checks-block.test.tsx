import { fireEvent, screen, within } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import type { CheckLine, InstrumentChecks } from '@/hooks/data/market';
import { mockApi, renderAt } from '@/test/render';
import { ChecksBlock } from './checks-block';

const line = (over: Partial<CheckLine> & Pick<CheckLine, 'key' | 'question' | 'level'>): CheckLine => ({
  reason: null,
  figures: {},
  labels: {},
  notes: [],
  ...over
});

const checks = (over: Partial<InstrumentChecks> = {}): InstrumentChecks => ({
  key: 'US0000000001',
  name: 'Acme Corp',
  checks: [
    line({
      key: 'price-vs-range',
      question: 'expensive',
      level: 'Ok',
      figures: { price: 90, base: 100, optimistic: 130, pessimistic: 70 },
      labels: { currency: 'USD' }
    }),
    line({ key: 'implied-return', question: 'expensive', level: 'NoData', reason: 'no-funnel-region' }),
    line({
      key: 'net-debt-ebitda',
      question: 'debt',
      level: 'Alert',
      figures: { ratio: 3.4, warn: 2, alert: 3 },
      labels: { year: '2025' }
    }),
    line({ key: 'payout', question: 'debt', level: 'NotApplicable', reason: 'financial' }),
    line({
      key: 'fall-12m',
      question: 'risk',
      level: 'Warn',
      figures: { move: -0.25, warn: 0.2, alert: 0.4 }
    })
  ],
  summary: {
    total: { alerts: 1, warnings: 1, ok: 1, info: 0, noData: 1 },
    perQuestion: {} as InstrumentChecks['summary']['perQuestion']
  },
  beforeOrder: [
    {
      key: 'market-closed',
      level: 'Info',
      figures: {},
      labels: { market: 'XNYS', opens: '2026-12-16T14:30:00Z', zone: 'America/New_York' }
    },
    { key: 'core-satellite', level: 'Info', figures: { min: 5, max: 10 }, labels: {} }
  ],
  market: 'XNYS',
  computedAt: '2026-12-15T22:30:00Z',
  paramsVersion: 3,
  funnelRun: null,
  funnelAsOf: null,
  reference: null,
  ...over
});

const path = '/api/market/instruments/US0000000001/checks';
const render = () => renderAt(<ChecksBlock instrumentKey="US0000000001" blocks={['checks']} />, '/market/US0000000001');

afterEach(() => vi.unstubAllGlobals());

describe('ChecksBlock', () => {
  it('counts alerts first and never gives an overall verdict', async () => {
    mockApi({ [path]: checks() });
    render();

    expect(await screen.findByTestId('checks-summary')).toHaveTextContent('1 alert · 1 warning · 1 fine · 1 no data');
    expect(screen.queryByText(/overall|score|grade/i)).not.toBeInTheDocument();
  });

  it('groups the lines under the five questions, the worst first, with a level a screen reader can read', async () => {
    mockApi({ [path]: checks() });
    render();

    fireEvent.click(await screen.findByRole('button', { name: /^Show/ }));
    const debt = (await screen.findByRole('heading', { name: 'Can it handle its debt?' })).closest('section')!;
    const items = within(debt).getAllByRole('listitem');
    expect(items[0]).toHaveAttribute('data-level', 'Alert');
    expect(items[0]).toHaveTextContent('Alert');
    expect(items[0]).toHaveTextContent('3.4'.replace('.', ',') + ' years of operating profit');
    expect(items[1]).toHaveAttribute('data-level', 'NotApplicable');
    expect(items[1]).toHaveTextContent('Does not apply to banks and insurers');
  });

  it('says "No data" with the reason, and never shows a missing figure as fine', async () => {
    mockApi({ [path]: checks() });
    render();

    fireEvent.click(await screen.findByRole('button', { name: /^Show/ }));
    const expensive = (await screen.findByRole('heading', { name: 'Is it expensive?' })).closest('section')!;
    const missing = expensive.querySelector('[data-check="implied-return"]')!;
    expect(missing).toHaveAttribute('data-level', 'NoData');
    expect(missing).toHaveTextContent('No data: this region does not enter the weekly screen yet.');
    expect(missing).not.toHaveTextContent(/fine/i);
  });

  it('folds the fine and no-data lines away by default, counts them apart, and opens them on request', async () => {
    mockApi({ [path]: checks() });
    render();

    const toggle = await screen.findByRole('button', { name: 'Show 1 fine · 1 without data · 1 does not apply' });
    expect(toggle).toHaveAttribute('aria-expanded', 'false');
    // The alert and the warning stay; the fine line, the missing figure and the one that does not apply are folded.
    expect(document.querySelector('[data-level="Alert"]')).not.toBeNull();
    expect(document.querySelector('[data-level="Warn"]')).not.toBeNull();
    for (const level of ['Ok', 'NoData', 'NotApplicable']) {
      expect(document.querySelector(`[data-check][data-level="${level}"]`)).toBeNull();
    }
    // A question whose lines are all folded still has its heading and says what is hidden, fine and no data apart.
    const expensive = screen.getByRole('heading', { name: 'Is it expensive?' }).closest('section')!;
    expect(expensive).toHaveTextContent('Hidden: 1 fine · 1 without data');
    // What does not apply is counted apart from what has no data.
    expect(screen.getByRole('heading', { name: 'Can it handle its debt?' }).closest('section')).toHaveTextContent(
      'Hidden: 1 does not apply'
    );

    fireEvent.click(toggle);
    expect(screen.getByRole('button', { name: 'Hide them' })).toHaveAttribute('aria-expanded', 'true');
    expect(document.querySelectorAll('[data-check]')).toHaveLength(5);
    expect(expensive).not.toHaveTextContent('Hidden:');
  });

  it('explains why a check matters, in two sentences, when asked', async () => {
    mockApi({ [path]: checks() });
    render();

    const alert = (await screen.findByRole('heading', { name: 'Can it handle its debt?' })).closest('section')!;
    expect(within(alert).getAllByText('Why does it matter?').length).toBeGreaterThan(0);
    expect(alert).toHaveTextContent('Net debt over EBITDA is how many years');
  });

  it('shows "Before you place an order" and the two fixed notes', async () => {
    mockApi({ [path]: checks() });
    render();

    expect(await screen.findByRole('heading', { name: 'Before you place an order' })).toBeInTheDocument();
    expect(screen.getByText(/market is closed now/)).toBeInTheDocument();
    expect(screen.getByText(/5–10 % of a portfolio/)).toBeInTheDocument();
    expect(screen.getByText('General information, not advice.')).toBeInTheDocument();
    expect(screen.getByText('Past returns do not guarantee future ones.')).toBeInTheDocument();
  });

  it('links a line to the block that shows its figure, only when the page has that block', async () => {
    mockApi({ [path]: checks() });
    renderAt(
      <ChecksBlock instrumentKey="US0000000001" blocks={['checks', 'annualAccounts']} />,
      '/market/US0000000001'
    );

    const debt = (await screen.findByRole('heading', { name: 'Can it handle its debt?' })).closest('section')!;
    expect(within(debt).getByRole('link', { name: 'See where the figure comes from' })).toHaveAttribute(
      'href',
      '#block-annualAccounts'
    );
    // The fall of the last 12 months would lead to the chart, which this page does not have.
    const risk = screen.getByRole('heading', { name: 'Is it risky?' }).closest('section')!;
    expect(within(risk).queryByRole('link')).toBeNull();
  });

  it('says so when the checks could not be loaded', async () => {
    mockApi({});
    render();

    expect(await screen.findByText('The checks could not be loaded.')).toBeInTheDocument();
  });
});
