import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import type { InstrumentDetail, InstrumentPage, InstrumentSummary } from '@/hooks/data/market';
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

    expect(await screen.findByText(/3 activos/)).toBeInTheDocument();
    const chips = screen.getByRole('group', { name: 'Tipo de activo' });
    expect(within(chips).getByRole('button', { name: /Todos/ })).toHaveAttribute('aria-pressed', 'true');
    expect(within(chips).getByRole('button', { name: /Acciones/ })).toHaveTextContent('1');
    // A type with nothing in it keeps its chip except "Otros", which only appears when something is there.
    expect(within(chips).queryByRole('button', { name: /Otros/ })).not.toBeInTheDocument();
    expect(screen.getByRole('link', { name: /Alfa AG/ })).toHaveAttribute('href', '/market/DE0000000001');
    expect(screen.getByText('ETC')).toBeInTheDocument();
    expect(screen.getByText(/orden es curado/i)).toBeInTheDocument();
  });

  it('puts the type in the address and asks the API for it', async () => {
    const calls = mockApi({ '/api/market/instruments': all });
    renderAt(<ExplorerPage />, '/market?type=crypto');

    await screen.findByRole('link', { name: /Bitcoin/ });
    expect(calls.some((call) => call.includes('type=crypto'))).toBe(true);
    expect(screen.getByRole('button', { name: /Cripto/ })).toHaveAttribute('aria-pressed', 'true');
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

    expect(await screen.findByText(/No hay resultados para «zzz»/)).toBeInTheDocument();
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
    TotalReturn: {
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
      'Evolución del precio',
      'Cotización',
      'Rentabilidad y riesgo',
      '¿Cuánto tendrías hoy?',
      'Dividendos',
      'Datos clave',
      'Sobre el activo',
      'Datos del catálogo'
    ]) {
      expect(screen.getByRole('heading', { name: title })).toBeInTheDocument();
    }
    expect(screen.getByText(/123,45/, { selector: 'p' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /Abrir en Trade Republic/ })).toHaveAttribute('target', '_blank');
    expect(screen.getByRole('link', { name: /Abrir en Trade Republic/ })).toHaveAttribute(
      'rel',
      expect.stringContaining('noopener')
    );
    expect(screen.getByText(/Fondo de acumulación/)).toBeInTheDocument();
    expect(screen.getByText(/Información general, no asesoramiento/)).toBeInTheDocument();
    // Too little history is not "no data": the figure says why.
    expect(screen.getByText('Sin datos: menos de 5 años de histórico')).toBeInTheDocument();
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
    expect(screen.queryByRole('heading', { name: 'Cotización' })).not.toBeInTheDocument();
    expect(screen.queryByRole('group', { name: 'Divisa' })).not.toBeInTheDocument();
    expect(screen.queryByRole('link', { name: /Trade Republic/ })).not.toBeInTheDocument();
    // The text is ours: no Wikipedia attribution.
    expect(screen.queryByText(/Wikipedia/)).not.toBeInTheDocument();
  });

  it('says in Spanish that a source failed and shows what was stored', async () => {
    mockApi({
      '/api/market/instruments/DE0000000001/history': history,
      '/api/market/instruments/DE0000000001/simulation': {},
      '/api/market/instruments/DE0000000001': detail({ notices: ['quote:rate-limited'] })
    });
    renderAt(<AssetPage />, '/market/DE0000000001', '/market/:key');

    expect(await screen.findByText(/No hemos podido actualizar la cotización/)).toBeInTheDocument();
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

    const link = await screen.findByRole('link', { name: /Alfa en Wikipedia/ });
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
