import { fireEvent, screen, within } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import type {
  CheckLine,
  InitialScreen,
  InstrumentAnalysis,
  InstrumentChecks,
  SavedAnalysis,
  ScreenLine
} from '@/hooks/data/market';
import { ChecksBlock } from '@/pages/market/blocks/checks-block';
import { mockApi, renderAt } from '@/test/render';

const line = (over: Partial<CheckLine> & Pick<CheckLine, 'key' | 'question' | 'level'>): CheckLine => ({
  reason: null,
  figures: {},
  labels: {},
  notes: [],
  ...over
});

const criterion = (over: Partial<ScreenLine> & Pick<ScreenLine, 'key' | 'outcome'>): ScreenLine => ({
  reason: null,
  figures: {},
  labels: {},
  ...over
});

const screenOf = (): InitialScreen => ({
  counts: { met: 5, notMet: 2, noData: 1, notApplicable: 1 },
  computedAt: '2026-12-15T22:30:00Z',
  lines: [
    criterion({ key: 'market-cap', outcome: 'Met', figures: { value: 52_000_000_000, threshold: 5_000_000_000 } }),
    criterion({
      key: 'revenue-cagr',
      outcome: 'NotMet',
      figures: { value: 0.052, threshold: 0.08 },
      labels: { firstYear: '2021', lastYear: '2025' }
    }),
    criterion({
      key: 'eps-cagr',
      outcome: 'Met',
      figures: { value: 0.12, threshold: 0.1 },
      labels: { firstYear: '2021', lastYear: '2025' }
    }),
    criterion({
      key: 'roic',
      outcome: 'Met',
      figures: { value: 0.19, threshold: 0.15 },
      labels: { year: '2025', taxBasis: 'notional' }
    }),
    criterion({ key: 'roe', outcome: 'NoData', reason: 'negative-equity' }),
    criterion({ key: 'net-margin', outcome: 'NotApplicable', reason: 'financial' }),
    criterion({ key: 'net-debt-ebitda', outcome: 'Met', reason: 'net-cash', figures: { threshold: 2 } }),
    criterion({ key: 'fcf-positive', outcome: 'NotMet', labels: { year: '2025' } }),
    criterion({ key: 'pe-band', outcome: 'Met', figures: { value: 18.2, low: 5, high: 30 } })
  ]
});

const checks = (over: Partial<InstrumentChecks> = {}): InstrumentChecks => ({
  key: 'US0000000001',
  name: 'Acme Corp',
  checks: [
    line({
      key: 'roic',
      question: 'business',
      level: 'Ok',
      figures: { value: 0.19, ok: 0.1, warn: 0.05, veryHigh: 0.2, taxRate: 0.25 },
      labels: { year: '2025', taxBasis: 'notional' },
      notes: ['notional-tax']
    }),
    line({
      key: 'eps-cagr',
      question: 'growth',
      level: 'Ok',
      figures: { rate: 0.12, good: 0.1, years: 4 },
      labels: { firstYear: '2021', lastYear: '2025' }
    }),
    line({
      key: 'fcf-per-share-cagr',
      question: 'growth',
      level: 'Warn',
      figures: { rate: -0.02, years: 4 },
      labels: { firstYear: '2021', lastYear: '2025' }
    }),
    line({ key: 'net-debt-ebitda', question: 'debt', level: 'Ok', reason: 'net-cash', labels: { year: '2025' } }),
    line({
      key: 'pe-band',
      question: 'expensive',
      level: 'Ok',
      figures: { pe: 18.2, low: 5, high: 30, alert: 50 },
      labels: { year: '2025' }
    }),
    line({
      key: 'p-fcf',
      question: 'expensive',
      level: 'Info',
      figures: { ratio: 21.5, yield: 0.046 },
      labels: { year: '2025' }
    }),
    line({ key: 'revenue-cagr', question: 'growth', level: 'NoData', reason: 'no-revenue' }),
    line({
      key: 'interest-coverage',
      question: 'debt',
      level: 'Alert',
      figures: { ratio: 1.4, ok: 5, alert: 2 },
      labels: { year: '2025' }
    })
  ],
  summary: {
    total: { alerts: 1, warnings: 1, ok: 4, info: 1, noData: 1 },
    perQuestion: {} as InstrumentChecks['summary']['perQuestion']
  },
  beforeOrder: [],
  market: null,
  computedAt: '2026-12-15T22:30:00Z',
  paramsVersion: 3,
  funnelRun: null,
  funnelAsOf: null,
  reference: null,
  screen: screenOf(),
  ...over
});

const analysisPath = '/api/market/instruments/US0000000001/analysis';

const analysisOf = (sections: SavedAnalysis['sections'], over: Partial<SavedAnalysis> = {}): InstrumentAnalysis => ({
  key: 'US0000000001',
  analysis: {
    version: 1,
    schemaVersion: 2,
    language: 'en',
    sections,
    context: {},
    assetClass: 'stock',
    savedBy: 'Alex',
    client: 'claude.ai',
    origin: 'Mcp',
    createdAt: '2026-12-12T10:00:00Z',
    outOfDate: false,
    outOfDateReason: null,
    ...over
  },
  versions: [{ version: 1, createdAt: '2026-12-12T10:00:00Z', savedBy: 'Alex', client: 'claude.ai', outOfDate: false }]
});

const path = '/api/market/instruments/US0000000001/checks';
const render = () =>
  renderAt(
    <ChecksBlock instrumentKey="US0000000001" blocks={['checks']} reference="US0000000001" />,
    '/market/US0000000001'
  );
const openChecklist = async () => {
  fireEvent.mouseDown(await screen.findByRole('tab', { name: 'Long-term checklist' }));
  return screen.findByTestId('checklist');
};

afterEach(() => vi.unstubAllGlobals());

describe('the long-term checklist tab', () => {
  it('keeps the by-question view as the first tab and the checklist behind its own', async () => {
    mockApi({ [path]: checks() });
    render();

    expect(await screen.findByRole('tab', { name: 'By question', selected: true })).toBeInTheDocument();
    expect(screen.queryByTestId('checklist')).not.toBeInTheDocument();
    expect(await openChecklist()).toBeInTheDocument();
    // The summary of the checks stays above both views.
    expect(screen.getByTestId('checks-summary')).toBeInTheDocument();
  });

  it('shows the five key indicators with their figures, "No data" where it is missing, and the assumed tax', async () => {
    mockApi({ [path]: checks() });
    render();
    const view = await openChecklist();

    const indicator = (id: string) => view.querySelector(`[data-indicator="${id}"]`)!;
    expect(indicator('roic')).toHaveTextContent('19,0 %');
    expect(indicator('roic')).toHaveTextContent('tax assumed');
    expect(indicator('eps')).toHaveTextContent('+12,0 % a year');
    expect(indicator('fcf')).toHaveTextContent('−2,0 % a year');
    expect(indicator('debt')).toHaveTextContent('net cash');
    expect(indicator('price')).toHaveTextContent('P/E 18,2');
    expect(indicator('price')).toHaveTextContent('P/FCF 21,5');
  });

  it('counts the nine criteria apart, never counts a missing one as met, and writes each outcome in words', async () => {
    mockApi({ [path]: checks() });
    render();
    await openChecklist();

    expect(screen.getByTestId('screen-summary')).toHaveTextContent(
      'Meets 5 of 9 · 2 not met · 1 without data · 1 does not apply'
    );
    const lines = screen.getByTestId('checklist-screen').querySelectorAll('[data-screen]');
    expect(lines).toHaveLength(9);
    const roe = screen.getByTestId('checklist-screen').querySelector('[data-screen="roe"]')!;
    expect(roe).toHaveAttribute('data-outcome', 'NoData');
    expect(roe).toHaveTextContent('No data: shareholders’ equity is not positive');
    expect(roe).toHaveTextContent('No data');
    expect(roe).not.toHaveTextContent(/met\b/i);
    const margin = screen.getByTestId('checklist-screen').querySelector('[data-screen="net-margin"]')!;
    expect(margin).toHaveTextContent('Does not apply to banks and insurers');
    const revenue = screen.getByTestId('checklist-screen').querySelector('[data-screen="revenue-cagr"]')!;
    expect(revenue).toHaveTextContent('Revenue grew 5,2 % a year (2021–2025), below 8 %.');
    expect(within(revenue as HTMLElement).getByText('Not met')).toBeInTheDocument();
  });

  it('does not colour a criterion that is not met like an alert', async () => {
    mockApi({ [path]: checks() });
    render();
    await openChecklist();

    const mark = screen.getByTestId('checklist-screen').querySelector('[data-screen="fcf-positive"] span')!;
    expect(mark.className).not.toMatch(/destructive|red|amber/);
  });

  it('lists the thirteen questions with the marks of their checks, and none has a mark of its own', async () => {
    mockApi({ [path]: checks() });
    render();
    const view = await openChecklist();

    const items = view.querySelectorAll('[data-item]');
    expect(items).toHaveLength(13);
    const debt = view.querySelector('[data-item="debt"]')!;
    expect(debt).toHaveTextContent('6. Its debt is manageable.');
    const marks = within(within(debt as HTMLElement).getByRole('group', { name: 'Marks of its checks' }));
    expect(marks.getByText('Fine')).toBeInTheDocument();
    expect(marks.getByText('Alert')).toBeInTheDocument();
    // The lines themselves are inside, with their sentences.
    expect(debt.querySelector('[data-check="interest-coverage"]')).toHaveTextContent('only 1,4 times');
  });

  it('says which questions are for the person and which are Claude’s, and offers the instruction once', async () => {
    mockApi({ [path]: checks() });
    render();
    const view = await openChecklist();

    expect(view.querySelector('[data-item="business-model"]')).toHaveTextContent('This one is for you to answer');
    expect(view.querySelector('[data-item="ten-years"]')).toHaveTextContent('nothing is stored about it');
    expect(view.querySelector('[data-item="moat"]')).toHaveTextContent('Not analysed yet.');
    expect(view.querySelector('[data-item="revenue"]')).not.toHaveTextContent('Claude’s part');
    expect(screen.getAllByDisplayValue('Analyze Acme Corp (US0000000001) with Mottainai')).toHaveLength(1);
  });

  it('shows Claude’s answers to the questions only reading can answer, with their marks and where they come from, and no instruction to copy', async () => {
    mockApi({
      [path]: checks(),
      [analysisPath]: analysisOf({
        summary: 's',
        performanceAndRisk: 'p',
        whatToWatch: 'w',
        businessModel: 'It sells **software** to banks.',
        moat: 'Switching costs are high.',
        moatMark: 'evidence',
        risks: 'Customer concentration (item 1A, filed 2026-02-20).',
        risksMark: 'concern'
      })
    });
    render();
    const view = await openChecklist();

    await within(view.querySelector('[data-item="moat"]') as HTMLElement).findByText('Claude finds signs of it');
    expect(view.querySelector('[data-item="moat"]')).toHaveTextContent('Switching costs are high.');
    expect(view.querySelector('[data-item="risks"]')).toHaveTextContent('Claude sees a concern');
    expect(view.querySelector('[data-item="risks"]')).toHaveTextContent('item 1A, filed 2026-02-20');
    // A text without a mark still shows; a question Claude did not answer says so.
    expect(view.querySelector('[data-item="business-model"]')).toHaveTextContent('software');
    expect(view.querySelector('[data-item="runway"]')).toHaveTextContent('Not analysed yet.');
    expect(view).toHaveTextContent('Claude’s part comes from the analysis saved on');
    expect(screen.queryByLabelText('Instruction to ask Claude')).not.toBeInTheDocument();
    // The questions only the person can answer are still theirs, whatever Claude wrote.
    expect(view.querySelector('[data-item="ten-years"]')).toHaveTextContent('nothing is stored about it');
  });

  it('renders Claude’s text as plain text, never as HTML', async () => {
    mockApi({
      [path]: checks(),
      [analysisPath]: analysisOf({
        summary: 's',
        performanceAndRisk: 'p',
        whatToWatch: 'w',
        moat: '<img src=x onerror=alert(1)> Strong.'
      })
    });
    render();
    const view = await openChecklist();

    await within(view.querySelector('[data-item="moat"]') as HTMLElement).findByText(/Strong\./);
    expect(view.querySelector('img')).toBeNull();
  });

  it('an analysis saved before the checklist says nothing to it, and the instruction to ask Claude stays', async () => {
    mockApi({
      [path]: checks(),
      [analysisPath]: analysisOf({ summary: 's', performanceAndRisk: 'p', whatToWatch: 'w' }, { schemaVersion: 1 })
    });
    render();
    const view = await openChecklist();

    expect(await screen.findByLabelText('Instruction to ask Claude')).toBeInTheDocument();
    expect(view.querySelector('[data-item="moat"]')).toHaveTextContent('Not analysed yet.');
    expect(view).not.toHaveTextContent('comes from the analysis saved on');
  });

  it('says the analysis Claude’s part comes from is old', async () => {
    mockApi({
      [path]: checks(),
      [analysisPath]: analysisOf(
        { summary: 's', performanceAndRisk: 'p', whatToWatch: 'w', moat: 'Strong.' },
        { outOfDate: true, outOfDateReason: 'age' }
      )
    });
    render();
    const view = await openChecklist();

    await within(view.querySelector('[data-item="moat"]') as HTMLElement).findByText('Strong.');
    expect(view).toHaveTextContent('more than 90 days old');
  });

  it('says the screen has not been computed when the server has none', async () => {
    mockApi({ [path]: checks({ screen: null }) });
    render();
    await openChecklist();

    expect(screen.getByText('The initial screen has not been computed for this stock yet.')).toBeInTheDocument();
    expect(screen.queryByTestId('screen-summary')).not.toBeInTheDocument();
  });
});
