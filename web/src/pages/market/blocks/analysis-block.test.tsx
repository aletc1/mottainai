import { fireEvent, screen, waitFor } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import type { InstrumentAnalysis, SavedAnalysis } from '@/hooks/data/market';
import { mockApi, renderAt } from '@/test/render';
import { AnalysisBlock } from './analysis-block';

const saved = (over: Partial<SavedAnalysis> = {}): SavedAnalysis => ({
  version: 2,
  schemaVersion: 1,
  language: 'en',
  sections: {
    summary: 'A **made-up** company.',
    performanceAndRisk: 'Up 10 % in 2025.\n\n- volatile\n- cyclical',
    whatToWatch: '<img src=x onerror=alert(1)> Debt.'
  },
  context: { history: { from: '2016-01-04', to: '2026-12-11', source: 'yahoo' }, quote: null },
  assetClass: 'stock',
  savedBy: 'Alex',
  client: 'claude.ai',
  origin: 'Mcp',
  createdAt: '2026-12-12T10:00:00Z',
  outOfDate: false,
  outOfDateReason: null,
  ...over
});

const filled = (analysis: SavedAnalysis = saved()): InstrumentAnalysis => ({
  key: 'ES0000000001',
  analysis,
  versions: [
    { version: 2, createdAt: '2026-12-12T10:00:00Z', savedBy: 'Alex', client: 'claude.ai', outOfDate: false },
    { version: 1, createdAt: '2026-09-01T10:00:00Z', savedBy: 'Sam', client: 'claude.ai', outOfDate: true }
  ]
});

const block = () => <AnalysisBlock instrumentKey="ES0000000001" name="Iberdrola" reference="ES0000000001" />;
const path = '/api/market/instruments/ES0000000001/analysis';

afterEach(() => vi.unstubAllGlobals());

describe('AnalysisBlock', () => {
  it('empty: gives the instruction to copy, and where to connect Claude', async () => {
    mockApi({ [path]: { key: 'ES0000000001', analysis: null, versions: [] } });
    renderAt(block(), '/market/ES0000000001');

    expect(await screen.findByText(/There is no analysis yet/)).toBeInTheDocument();
    expect(screen.getByLabelText('Instruction to ask Claude')).toHaveValue(
      'Analyze Iberdrola (ES0000000001) with Mottainai'
    );
    expect(screen.getByRole('button', { name: 'Copy instruction' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /Connected apps/ })).toHaveAttribute('href', '/account');
  });

  it('filled: shows the sections, who saved it, the data date, the fixed note and the earlier versions, as text only', async () => {
    mockApi({ [path]: filled() });
    const { container } = renderAt(block(), '/market/ES0000000001');

    expect(await screen.findByRole('heading', { name: 'Summary' })).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Performance and risk' })).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'What to watch' })).toBeInTheDocument();
    expect(screen.queryByRole('heading', { name: 'Income' })).not.toBeInTheDocument();
    expect(screen.getByText('made-up').tagName).toBe('STRONG');
    expect(screen.getByText(/Saved by Alex with claude.ai on/)).toBeInTheDocument();
    expect(screen.getByText(/App data from 11\/12\/2026/)).toBeInTheDocument();
    expect(screen.getByText(/General information, not advice/)).toBeInTheDocument();
    expect(screen.getByText(/Version 1/)).toBeInTheDocument();
    expect(container.querySelector('img')).toBeNull();
    expect(screen.queryByText(/more than 90 days/)).not.toBeInTheDocument();
  });

  it('out of date: says why and offers the same instruction', async () => {
    mockApi({ [path]: filled(saved({ outOfDate: true, outOfDateReason: 'age' })) });
    renderAt(block(), '/market/ES0000000001');

    expect(await screen.findByText(/more than 90 days old/)).toBeInTheDocument();
    expect(screen.getByLabelText('Instruction to ask Claude')).toBeInTheDocument();
  });

  it('asks before deleting, then deletes the version it shows', async () => {
    const calls = mockApi({ '/auth/csrf': { token: 'token' }, [path]: filled() });
    renderAt(block(), '/market/ES0000000001');
    fireEvent.click(await screen.findByRole('button', { name: 'Delete' }));

    expect(screen.getByRole('dialog', { name: 'Delete version 2?' })).toBeInTheDocument();
    expect(calls.some((call) => call.endsWith('/analysis/2'))).toBe(false);

    fireEvent.click(screen.getByRole('button', { name: 'Delete it' }));
    await waitFor(() => expect(calls.some((call) => call.endsWith('/analysis/2'))).toBe(true));
  });

  it('opens an earlier version through its own address', async () => {
    const calls = mockApi({ [path]: filled() });
    renderAt(block(), '/market/ES0000000001');
    fireEvent.click(await screen.findByRole('button', { name: /Version 1/ }));

    await waitFor(() => expect(calls.some((call) => call.includes('analysis?version=1'))).toBe(true));
  });

  it('shows the checklist sections of a version 2 analysis with their marks, as text only', async () => {
    mockApi({
      [path]: filled(
        saved({
          schemaVersion: 2,
          sections: {
            summary: 's',
            performanceAndRisk: 'p',
            whatToWatch: 'w',
            moat: 'Switching costs. <b>bold</b>',
            moatMark: 'evidence',
            risks: 'Concentration.',
            risksMark: 'concern'
          }
        })
      )
    });
    const { container } = renderAt(block(), '/market/ES0000000001');

    expect(await screen.findByRole('heading', { name: 'Lasting competitive advantages' })).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Risks to the business' })).toBeInTheDocument();
    expect(screen.getByText('The sources show signs of it')).toBeInTheDocument();
    expect(screen.getByText('The sources show a concern')).toBeInTheDocument();
    expect(container.querySelector('b')).toBeNull();
    // A mark is never a section of its own.
    expect(screen.queryByRole('heading', { name: /Mark/ })).not.toBeInTheDocument();
  });
});
