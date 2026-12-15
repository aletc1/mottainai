import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { setLanguage } from '@/lib/i18n/language';
import type { InstrumentChecks, InstrumentDetail, InstrumentPage, InstrumentSummary } from '@/hooks/data/market';
import { mockApi, renderAt } from '@/test/render';
import { AssetPage } from './asset-page';
import { ExplorerPage } from './explorer-page';

const summary = (over: Partial<InstrumentSummary> & { key: string; name: string }): InstrumentSummary => ({
  isin: null,
  subtitle: null,
  assetClass: 'stock',
  etpKind: null,
  ticker: null,
  country: null,
  logoUrl: null,
  derivatives: [],
  ...over
});

const counts = { all: 3, stock: 1, etp: 1, crypto: 1, index: 0, commodity: 0, cash: 0, other: 0 };
const all: InstrumentPage = {
  items: [
    summary({ key: 'DE0000000001', name: 'Alfa AG', isin: 'DE0000000001', ticker: 'ALF', subtitle: 'Alemania' }),
    summary({ key: 'IE0000000001', name: 'Mundo ETF', assetClass: 'etp', etpKind: 'etc' }),
    summary({ key: 'bitcoin', name: 'Bitcoin', assetClass: 'crypto' })
  ],
  total: 3,
  counts
};

afterEach(() => vi.unstubAllGlobals());

describe('ExplorerPage', () => {
  it('shows the total, the chips with their counts and a card per instrument', async () => {
    mockApi({ '/api/market/instruments': all });
    renderAt(<ExplorerPage />, '/market');

    expect(await screen.findByText(/3 assets/)).toBeInTheDocument();
    const chips = screen.getByRole('group', { name: 'Asset type' });
    expect(within(chips).getByRole('button', { name: /All/ })).toHaveAttribute('aria-pressed', 'true');
    expect(within(chips).getByRole('button', { name: /Stocks/ })).toHaveTextContent('1');
    // A type with nothing in it keeps its chip except "Otros", which only appears when something is there.
    expect(within(chips).queryByRole('button', { name: /Other/ })).not.toBeInTheDocument();
    expect(screen.getByRole('link', { name: /Alfa AG/ })).toHaveAttribute('href', '/market/DE0000000001');
    expect(screen.getByText('ETC')).toBeInTheDocument();
    expect(screen.getByText(/order is curated/i)).toBeInTheDocument();
  });

  it('names a stock by its sector in the interface language, and keeps the catalogue subtitle for the rest', async () => {
    mockApi({
      '/api/market/instruments': {
        ...all,
        items: [
          { ...all.items[0], sectorKey: 'industrials', industryKey: null },
          { ...all.items[1], subtitle: 'Un fondo' },
          all.items[2]
        ]
      }
    });
    renderAt(<ExplorerPage />, '/market');

    // The sector is also an option of the explorer's filter, so look inside the card.
    const alfa = await screen.findByRole('link', { name: /Alfa AG/ });
    expect(within(alfa).getByText('Industrials')).toBeInTheDocument();
    expect(screen.queryByText('Alemania')).not.toBeInTheDocument(); // the sector replaces the country line
    expect(screen.getByText('Un fondo')).toBeInTheDocument();
  });

  it('marks the cards the family has an analysis of, and says when it is out of date', async () => {
    mockApi({
      '/api/market/instruments': {
        ...all,
        items: [
          { ...all.items[0], analysis: { savedAt: '2026-12-12T10:00:00Z', outOfDate: false } },
          { ...all.items[1], analysis: { savedAt: '2026-01-02T10:00:00Z', outOfDate: true } },
          all.items[2]
        ]
      }
    });
    renderAt(<ExplorerPage />, '/market');

    expect(await screen.findByText('Analysed 12/12/2026')).toBeInTheDocument();
    expect(screen.getByText('Analysis out of date')).toBeInTheDocument();
    expect(screen.getAllByText(/Analys/)).toHaveLength(2);
  });

  it('puts the type in the address and asks the API for it', async () => {
    const calls = mockApi({ '/api/market/instruments': all });
    renderAt(<ExplorerPage />, '/market?type=crypto');

    await screen.findByRole('link', { name: /Bitcoin/ });
    expect(calls.some((call) => call.includes('type=crypto'))).toBe(true);
    expect(screen.getByRole('button', { name: /Crypto/ })).toHaveAttribute('aria-pressed', 'true');
  });

  it('searches after a pause, not on every key', async () => {
    const calls = mockApi({ '/api/market/instruments': all });
    renderAt(<ExplorerPage />, '/market');
    await screen.findByRole('link', { name: /Alfa AG/ });

    fireEvent.change(screen.getByRole('searchbox'), { target: { value: 'alf' } });
    expect(calls.filter((call) => call.includes('q=alf'))).toHaveLength(0);
    await waitFor(() => expect(calls.some((call) => call.includes('q=alf'))).toBe(true));
  });

  it('says so when nothing matches', async () => {
    mockApi({
      '/api/market/instruments': { items: [], total: 0, counts: { ...counts, all: 0, stock: 0, etp: 0, crypto: 0 } }
    });
    renderAt(<ExplorerPage />, '/market?q=zzz');

    expect(await screen.findByText(/No results for "zzz"/)).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Look it up and add it' })).not.toBeInTheDocument(); // not an ISIN
  });

  it('offers to look up an ISIN the catalogue does not list, and opens the asset that was added', async () => {
    const calls: { method: string; path: string; body: unknown }[] = [];
    vi.stubGlobal(
      'fetch',
      vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
        const path = String(input);
        const method = init?.method ?? 'GET';
        calls.push({ method, path, body: init?.body ? JSON.parse(String(init.body)) : undefined });
        const json = (value: unknown) =>
          new Response(JSON.stringify(value), { status: 200, headers: { 'content-type': 'application/json' } });
        if (path.startsWith('/auth/csrf')) return json({ token: 't' });
        if (path === '/api/market/instruments/lookup')
          return json(summary({ key: 'JP3726800000', name: 'JAPAN TOBACCO INC' }));
        return json({ items: [], total: 0, counts: { ...counts, all: 0, stock: 0, etp: 0, crypto: 0 } });
      })
    );
    renderAt(<ExplorerPage />, '/market?q=jp3726800000');

    expect(await screen.findByText('JP3726800000 is not in the catalogue.')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Look it up and add it' }));

    await waitFor(() => expect(calls.some((c) => c.method === 'POST')).toBe(true));
    const post = calls.find((c) => c.method === 'POST')!;
    expect(post.path).toBe('/api/market/instruments/lookup');
    expect(post.body).toEqual({ isin: 'JP3726800000' });
  });
});

const detail = (over: Partial<InstrumentDetail> = {}): InstrumentDetail => ({
  header: summary({ key: 'DE0000000001', name: 'Alfa AG', isin: 'DE0000000001', ticker: 'ALF' }),
  isActive: true,
  currency: 'EUR',
  brokerUrl: 'https://app.traderepublic.com/instrument/DE0000000001',
  cannotBeBought: false,
  blocks: ['chart', 'quote', 'risk', 'simulator', 'dividends', 'keyData', 'about', 'catalogue'],
  quote: {
    price: 123.45,
    change: 1,
    changePercent: 0.82,
    dayLow: 120,
    dayHigh: 125,
    low52Week: 90,
    high52Week: 130,
    previousClose: 122.45,
    volume: 1500000,
    exchange: 'Xetra',
    currency: 'EUR',
    originalCurrency: 'EUR',
    marketTime: null,
    source: 'yahoo',
    fetchedAt: '2026-12-11T17:45:00Z',
    marketOpen: false
  },
  risk: {
    PriceOnly: {
      asOfDate: '2026-12-11',
      yearsOfHistory: 3,
      annualisedReturn10Y: 0.12,
      annualisedReturn5Y: null,
      volatility: 0.2,
      maxDrawdown: 0.3,
      bestYear: 2024,
      bestYearReturn: 0.4,
      worstYear: 2022,
      worstYearReturn: -0.2,
      totalReturn: 0.4,
      worst12Months: -0.25,
      returnRiskRatio: 0.6,
      positiveMonthsPct: 0.6,
      currency: 'EUR',
      computedAt: '2026-12-11T18:00:00Z'
    }
  },
  keyData: null,
  annualAccounts: null,
  dividends: {
    distribution: 'accumulating',
    annualRate: null,
    yield: null,
    payoutRatio: null,
    nextExDate: null,
    trailingTwelveMonths: null,
    currency: null,
    events: [],
    source: null,
    fetchedAt: null
  },
  about: null,
  catalogue: null,
  notices: [],
  ...over
});

const YAHOO_EXTRA = {
  source: 'yahoo-fundamentals',
  form: null,
  filedOn: null,
  dateBasis: null,
  grossProfit: null,
  ebitda: null,
  epsDiluted: null,
  totalAssets: null,
  flags: {}
};

const history = {
  range: '1Y',
  basis: 'TotalReturn',
  currency: 'EUR',
  originalCurrency: 'EUR',
  points: [
    { at: '2026-01-02T00:00:00+00:00', value: 100 },
    { at: '2026-12-11T00:00:00+00:00', value: 123.45 }
  ],
  source: 'yahoo',
  fetchedAt: '2026-12-11T17:45:00Z',
  marketOpen: false,
  notice: null
};

describe('AssetPage', () => {
  it('shows the blocks the API lists, each with its title and where it comes from', async () => {
    mockApi({
      '/api/market/instruments/DE0000000001/history': history,
      '/api/market/instruments/DE0000000001/simulation': {
        basis: 'TotalReturn',
        years: 5,
        currency: 'EUR',
        originalCurrency: 'EUR',
        result: {
          startMonth: '2022-01-01',
          months: 60,
          contributed: 13000,
          todayMonthly: 15000,
          todayLumpSum: 16000,
          truncated: false,
          points: []
        }
      },
      '/api/market/instruments/DE0000000001': detail()
    });
    renderAt(<AssetPage />, '/market/DE0000000001', '/market/:key');

    expect(await screen.findByRole('heading', { level: 1, name: 'Alfa AG' })).toBeInTheDocument();
    for (const title of [
      'Price history',
      'Quote',
      'Return and risk',
      'How much would you have today?',
      'Dividends',
      'Key data',
      'About the asset',
      'Catalogue data'
    ]) {
      expect(screen.getByRole('heading', { name: title })).toBeInTheDocument();
    }
    expect(screen.getByText(/123,45/, { selector: 'p' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /Open in Trade Republic/ })).toHaveAttribute('target', '_blank');
    expect(screen.getByRole('link', { name: /Open in Trade Republic/ })).toHaveAttribute(
      'rel',
      expect.stringContaining('noopener')
    );
    expect(screen.getByText(/Accumulating fund/)).toBeInTheDocument();
    expect(screen.getByText(/General information, not financial advice/)).toBeInTheDocument();
    // Too little history is not "no data": the figure says why.
    expect(screen.getByText('No data: less than 5 years of history')).toBeInTheDocument();
  });

  it('keeps the key figures in a bar of their own: price, change, 52-week range and the check counts', async () => {
    mockApi({
      '/api/market/instruments/DE0000000001/history': history,
      '/api/market/instruments/DE0000000001/simulation': {},
      '/api/market/instruments/DE0000000001/checks': {
        key: 'DE0000000001',
        name: 'Alfa AG',
        checks: [],
        summary: {
          total: { alerts: 2, warnings: 1, ok: 5, info: 0, noData: 1 },
          perQuestion: {} as InstrumentChecks['summary']['perQuestion']
        },
        beforeOrder: [],
        market: null,
        computedAt: null,
        paramsVersion: null,
        funnelRun: null,
        funnelAsOf: null,
        reference: null
      },
      '/api/market/instruments/DE0000000001': detail({ blocks: ['chart', 'simulator', 'checks', 'quote'] })
    });
    renderAt(<AssetPage />, '/market/DE0000000001', '/market/:key');

    const bar = await screen.findByRole('region', { name: 'Key figures' });
    expect(within(bar).getByText(/123,45/)).toBeInTheDocument();
    expect(within(bar).getByText(/0,82/)).toBeInTheDocument();
    expect(within(bar).getByText('Market closed')).toBeInTheDocument();
    expect(within(bar).getByText(/90,00.*130,00/)).toBeInTheDocument();
    // Counts only, as a link to the checks; no grade.
    const counts = await within(bar).findByRole('img', { name: /2 alerts/ });
    expect(counts.closest('a')).toHaveAttribute('href', '#block-checks');
  });

  it('has no bar of key figures while a stock without a quote waits for its checks', async () => {
    const json = (value: unknown) =>
      new Response(JSON.stringify(value), { status: 200, headers: { 'content-type': 'application/json' } });
    vi.stubGlobal(
      'fetch',
      vi.fn(async (input: RequestInfo | URL) => {
        const path = String(input);
        if (path.endsWith('/checks')) return new Promise<Response>(() => {}); // never answers
        if (path.includes('/history')) return json(history);
        return json(detail({ blocks: ['chart', 'checks'], quote: null }));
      })
    );
    renderAt(<AssetPage />, '/market/DE0000000001', '/market/:key');

    expect(await screen.findByRole('heading', { level: 1, name: 'Alfa AG' })).toBeInTheDocument();
    expect(screen.queryByRole('region', { name: 'Key figures' })).not.toBeInTheDocument();
  });

  it('shows the annual accounts as a table with its source, the conversion and the personal-use note', async () => {
    mockApi({
      '/api/market/instruments/DE0000000001/history': history,
      '/api/market/instruments/DE0000000001/simulation': {},
      '/api/market/instruments/DE0000000001': detail({
        blocks: ['annualAccounts'],
        annualAccounts: {
          currency: 'USD',
          accountsCurrency: 'EUR',
          converted: true,
          years: [
            {
              fiscalYear: 2024,
              periodEnd: '2024-12-31',
              revenue: 1_000_000_000,
              operatingIncome: null,
              netIncome: 100_000_000,
              freeCashFlow: null,
              netDebt: 50_000_000,
              dilutedShares: 20_000_000,
              debtIncludesLeases: true,
              ...YAHOO_EXTRA
            },
            {
              fiscalYear: 2025,
              periodEnd: '2025-12-31',
              revenue: 1_500_000_000,
              operatingIncome: null,
              netIncome: 130_000_000,
              freeCashFlow: null,
              netDebt: null,
              dilutedShares: null,
              debtIncludesLeases: true,
              ...YAHOO_EXTRA
            }
          ],
          source: 'yahoo-fundamentals',
          fetchedAt: '2026-12-10T01:50:00Z',
          personalUse: true
        }
      })
    });
    renderAt(<AssetPage />, '/market/DE0000000001', '/market/:key');

    expect(await screen.findByRole('heading', { name: 'Annual accounts' })).toBeInTheDocument();
    const table = screen.getByRole('table', { name: 'Annual accounts in USD' });
    expect(within(table).getByRole('rowheader', { name: '2025' })).toBeInTheDocument();
    // A figure the source did not give says "No data", never a zero.
    expect(within(table).getAllByText('No data').length).toBeGreaterThanOrEqual(4);
    expect(screen.getByText('Fiscal years 2024 to 2025, amounts in USD.')).toBeInTheDocument();
    expect(screen.getByText(/Converted from EUR to USD at the ECB rate/)).toBeInTheDocument();
    expect(screen.getByText(/Source for personal use/)).toBeInTheDocument();
    expect(screen.getByText(/Net debt includes lease liabilities/)).toBeInTheDocument();
    expect(screen.getAllByText(/Yahoo Finance/).length).toBeGreaterThan(0);
  });

  it('shows each year with its official source and filing date, marks derived figures and opens the last five years', async () => {
    const year = (fiscalYear: number, over = {}) => ({
      fiscalYear,
      periodEnd: `${fiscalYear}-12-31`,
      revenue: 1_000_000_000,
      operatingIncome: 200_000_000,
      netIncome: 100_000_000,
      freeCashFlow: 90_000_000,
      netDebt: 50_000_000,
      dilutedShares: 20_000_000,
      debtIncludesLeases: false,
      source: 'sec',
      form: '10-K',
      filedOn: `${fiscalYear + 1}-02-20`,
      dateBasis: 'filed',
      grossProfit: 400_000_000,
      ebitda: 250_000_000,
      epsDiluted: 5.25,
      totalAssets: 3_000_000_000,
      flags: {},
      ...over
    });
    mockApi({
      '/api/market/instruments/DE0000000001/history': history,
      '/api/market/instruments/DE0000000001/simulation': {},
      '/api/market/instruments/DE0000000001': detail({
        blocks: ['annualAccounts'],
        annualAccounts: {
          currency: 'USD',
          accountsCurrency: 'USD',
          converted: false,
          years: [
            ...[2018, 2019, 2020, 2021, 2022, 2023, 2024].map((fy) => year(fy)),
            year(2025, { flags: { ebitda: ['derived'] } })
          ],
          source: 'sec',
          fetchedAt: '2026-12-10T01:50:00Z',
          personalUse: false
        }
      })
    });
    renderAt(<AssetPage />, '/market/DE0000000001', '/market/:key');

    const table = await screen.findByRole('table', { name: 'Annual accounts in USD' });
    // The last five years first, each with where it comes from and when it was filed.
    expect(within(table).queryByRole('rowheader', { name: '2020' })).not.toBeInTheDocument();
    expect(within(table).getByRole('rowheader', { name: '2021' })).toBeInTheDocument();
    expect(within(table).getAllByText('SEC 10-K · filed 20/2/2026').length).toBe(1);
    expect(within(table).getByLabelText('calculated from other filed figures')).toBeInTheDocument();
    expect(screen.getByText(/Marked figures were not filed as such/)).toBeInTheDocument();
    expect(screen.queryByText(/Source for personal use/)).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Show all 8 years' }));
    expect(within(table).getByRole('rowheader', { name: '2018' })).toBeInTheDocument();
    expect(screen.getByText('Fiscal years 2018 to 2025, amounts in USD.')).toBeInTheDocument();
  });

  it('says why the annual accounts are missing when the personal-use source is off', async () => {
    mockApi({
      '/api/market/instruments/DE0000000001/history': history,
      '/api/market/instruments/DE0000000001/simulation': {},
      '/api/market/instruments/DE0000000001': detail({
        blocks: ['annualAccounts'],
        notices: ['fundamentals:personal-use-disabled']
      })
    });
    renderAt(<AssetPage />, '/market/DE0000000001', '/market/:key');

    expect(await screen.findByText('No data: the source of company accounts is switched off.')).toBeInTheDocument();
    expect(screen.getByText(/the source of company data is switched off/)).toBeInTheDocument();
  });

  it('hides the blocks a cash account does not have and has no buy link or toggles', async () => {
    mockApi({
      '/api/market/instruments/cash-trade-republic': detail({
        header: summary({ key: 'cash-trade-republic', name: 'Cuenta remunerada', assetClass: 'cash' }),
        blocks: ['about', 'catalogue'],
        brokerUrl: null,
        quote: null,
        risk: {},
        dividends: null,
        about: {
          title: 'Cuenta remunerada',
          text: 'Texto propio',
          language: 'es',
          sourceUrl: '',
          licence: 'Propio',
          fetchedAt: '2026-12-01T00:00:00Z'
        }
      })
    });
    renderAt(<AssetPage />, '/market/cash-trade-republic', '/market/:key');

    expect(await screen.findByText('Texto propio')).toBeInTheDocument();
    expect(screen.queryByRole('heading', { name: 'Quote' })).not.toBeInTheDocument();
    expect(screen.queryByRole('group', { name: 'Currency' })).not.toBeInTheDocument();
    expect(screen.queryByRole('link', { name: /Trade Republic/ })).not.toBeInTheDocument();
    // The text is ours: no Wikipedia attribution.
    expect(screen.queryByText(/Wikipedia/)).not.toBeInTheDocument();
  });

  it('says in words that a source failed and shows what was stored', async () => {
    mockApi({
      '/api/market/instruments/DE0000000001/history': history,
      '/api/market/instruments/DE0000000001/simulation': {},
      '/api/market/instruments/DE0000000001': detail({ notices: ['quote:rate-limited'] })
    });
    renderAt(<AssetPage />, '/market/DE0000000001', '/market/:key');

    expect(await screen.findByText(/We could not update the quote/)).toBeInTheDocument();
    expect(screen.queryByText(/rate-limited/)).not.toBeInTheDocument();
  });

  it('attributes Wikipedia text with its licence and a link', async () => {
    mockApi({
      '/api/market/instruments/DE0000000001/history': history,
      '/api/market/instruments/DE0000000001/simulation': {},
      '/api/market/instruments/DE0000000001': detail({
        about: {
          title: 'Alfa',
          text: 'Una empresa.',
          language: 'es',
          sourceUrl: 'https://es.wikipedia.org/wiki/Alfa',
          licence: 'CC BY-SA 4.0',
          fetchedAt: '2026-12-01T00:00:00Z'
        }
      })
    });
    renderAt(<AssetPage />, '/market/DE0000000001', '/market/:key');

    const link = await screen.findByRole('link', { name: /Alfa on Wikipedia/ });
    expect(link).toHaveAttribute('href', 'https://es.wikipedia.org/wiki/Alfa');
    expect(screen.getByText(/CC BY-SA 4.0/)).toBeInTheDocument();
  });

  it('never calls the API with a key that is not an ISIN or a seed key', () => {
    const calls = mockApi({});
    renderAt(<AssetPage />, '/market/..%2Fadmin', '/market/:key');

    expect(screen.getByRole('heading', { name: 'Page not found' })).toBeInTheDocument();
    expect(calls).toHaveLength(0);
  });
});

describe('Spanish', () => {
  it('shows the explorer in Spanish when the language is Spanish', async () => {
    setLanguage('es');
    mockApi({ '/api/market/instruments': all });
    renderAt(<ExplorerPage />, '/market');

    expect(await screen.findByText(/3 activos/)).toBeInTheDocument();
    expect(screen.getByRole('group', { name: 'Tipo de activo' })).toBeInTheDocument();
    expect(screen.getByText(/orden es curado/i)).toBeInTheDocument();
    expect(screen.getByRole('searchbox', { name: 'Buscar por nombre, ticker o ISIN' })).toBeInTheDocument();
  });

  it('shows the asset page blocks and a notice in Spanish', async () => {
    setLanguage('es');
    mockApi({
      '/api/market/instruments/DE0000000001/history': history,
      '/api/market/instruments/DE0000000001/simulation': {},
      '/api/market/instruments/DE0000000001': detail({ notices: ['quote:rate-limited'] })
    });
    renderAt(<AssetPage />, '/market/DE0000000001', '/market/:key');

    expect(await screen.findByRole('heading', { name: 'Evolución del precio' })).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Rentabilidad y riesgo' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /Abrir en Trade Republic/ })).toBeInTheDocument();
    expect(screen.getByText(/No hemos podido actualizar la cotización/)).toBeInTheDocument();
    expect(screen.getByText(/Información general, no asesoramiento/)).toBeInTheDocument();
  });
});
