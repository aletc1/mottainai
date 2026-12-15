import { fireEvent, screen, within } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { setLanguage } from '@/lib/i18n/language';
import { funnel, runs, stubApi } from '@/test/focus-fixtures';
import { renderAt } from '@/test/render';
import { FunnelBlock } from './funnel-block';

const routes = (over: Record<string, unknown> = {}) => ({
  '/api/market/instruments/ES0000000001/funnel': funnel(),
  '/api/market/runs': runs(),
  ...over
});

const show = () => renderAt(<FunnelBlock instrumentKey="ES0000000001" />, '/market/ES0000000001');

afterEach(() => vi.unstubAllGlobals());

describe('the funnel block of a stock', () => {
  it('says where it stands this week, with the total, since when it is in focus and how many weeks', async () => {
    stubApi(routes());
    show();

    expect(await screen.findByRole('heading', { name: 'Funnel and fundamentals' })).toBeInTheDocument();
    expect(await screen.findByText(/Place 12 of 1\.834 in the global ranking/)).toBeInTheDocument();
    expect(screen.getByText(/in the global focus list since 2\/11\/2026 \(6 weeks in a row\)/)).toBeInTheDocument();
    expect(screen.getByText(/in the focus list of Europe since/)).toBeInTheDocument();
    expect(screen.getByText('weekly screen of 14/12/2026 · parameters v2')).toBeInTheDocument();
  });

  it('explains why with a sentence per percentile and the figures behind them, with year, currency, source and how they were got', async () => {
    stubApi(routes());
    show();

    expect(await screen.findByText('Earns more from its assets than 82 % of its sector.')).toBeInTheDocument();
    expect(screen.getByText('Cheaper against its EBITDA than 71 % of its sector.')).toBeInTheDocument();
    const table = screen.getByRole('table', { name: /Ratios used by the screen/ });
    const quality = within(table).getByText('Operating income over total assets').closest('tr')!;
    expect(quality).toHaveTextContent('12,0 %');
    expect(quality).toHaveTextContent('2025 · EUR · Yahoo Finance');
    const fcf = within(table).getByText('Free cash flow over market value').closest('tr')!;
    expect(fcf).toHaveTextContent('derived: operating cash flow minus capital spending');
    expect(screen.queryByText(/compared with all the companies|too few companies/)).not.toBeInTheDocument();
  });

  it('says when a sector had too few companies and it was compared with all of them', async () => {
    const data = funnel();
    stubApi(
      routes({
        '/api/market/instruments/ES0000000001/funnel': { ...data, ratios: { ...data.ratios, peerLevel: 'all' } }
      })
    );
    show();

    expect(await screen.findByText('Earns more from its assets than 82 % of all the companies.')).toBeInTheDocument();
    expect(screen.getByText(/Its sector had too few companies/)).toBeInTheDocument();
  });

  it('draws the valuation range with today’s price, the implied return, where the exit ratio came from and the fixed notes', async () => {
    stubApi(routes());
    show();

    const bar = await screen.findByRole('img', {
      name: /Today’s price 10,00 EUR; valuation range from 8,00 EUR to 15,00 EUR, base 12,00 EUR/
    });
    expect(bar).toHaveAccessibleName(/The price is inside the range/);
    expect(screen.getByText('Implied return: +8,3 % a year')).toBeInTheDocument();
    expect(screen.getByText('exit price-to-earnings from its own history')).toBeInTheDocument();
    expect(screen.getByText('A range calculated with fixed rules, not a target price.')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'How the range is calculated' }));
    expect(screen.getByText(/discounted at 9 % a year/)).toBeInTheDocument();
  });

  it('says why there is no range, in words', async () => {
    const data = funnel();
    stubApi(
      routes({
        '/api/market/instruments/ES0000000001/funnel': {
          ...data,
          valuation: { ...data.valuation, reason: 'negative-eps', pessimistic: null, base: null, optimistic: null }
        }
      })
    );
    show();

    expect(
      await screen.findByText('No range: Earnings per share are negative, so there is no range.')
    ).toBeInTheDocument();
    expect(screen.queryByRole('img', { name: /valuation range/ })).not.toBeInTheDocument();
  });

  it('shows its rank over the latest screens, with the gap where it was not ranked, and the same numbers as a table', async () => {
    stubApi(routes());
    show();

    expect(
      await screen.findByText('Ranked in 2 of the latest screens, between place 12 and place 20.')
    ).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Show table' }));
    const table = screen.getByRole('table', { name: 'Rank in each screen' });
    expect(
      within(table)
        .getAllByRole('row')
        .slice(1)
        .map((row) => row.textContent)
    ).toEqual(['30/11/202620', '7/12/2026Not ranked', '14/12/202612']);
  });

  it('says why it is not in the ranking and which step stopped it', async () => {
    const data = funnel();
    stubApi(
      routes({
        '/api/market/instruments/ES0000000001/funnel': {
          ...data,
          stage: 2,
          reason: 'Filter',
          failedRule: 'dilution',
          globalRank: null,
          global: null,
          inRegion: null,
          valuation: null
        }
      })
    );
    show();

    expect(
      await screen.findByText('Not in the ranking: it does not meet: its share count grows more than 2 % a year')
    ).toBeInTheDocument();
    expect(screen.getByText('It stopped at the step “Filters”.')).toBeInTheDocument();
    expect(screen.getByText(/No range: The screen stopped before it could calculate a range\./)).toBeInTheDocument();
  });

  it('lists what is missing when a company stops for want of data', async () => {
    const data = funnel();
    stubApi(
      routes({
        '/api/market/instruments/ES0000000001/funnel': {
          ...data,
          stage: 2,
          reason: 'Data',
          failedRule: 'free-cash-flow',
          globalRank: null
        }
      })
    );
    show();

    expect(await screen.findByText('Not in the ranking: missing data: free cash flow')).toBeInTheDocument();
    expect(screen.getByText('Looked for in Yahoo Finance, which has no figure for it.')).toBeInTheDocument();
  });

  it('says a region the funnel does not rank is not in it yet', async () => {
    stubApi(
      routes({ '/api/market/instruments/ES0000000001/funnel': { status: 404, body: { title: 'region-not-ranked' } } })
    );
    show();

    expect(await screen.findByText(/This region does not enter the funnel yet\./)).toBeInTheDocument();
  });

  it('says so when the screen has not evaluated the stock or has not run', async () => {
    stubApi(
      routes({ '/api/market/instruments/ES0000000001/funnel': { status: 404, body: { title: 'not-evaluated' } } })
    );
    const first = show();
    expect(await screen.findByText('The latest screen did not evaluate this stock.')).toBeInTheDocument();
    first.unmount();

    stubApi(
      routes({ '/api/market/instruments/ES0000000001/funnel': { status: 404, body: { title: 'no-funnel-run' } } })
    );
    show();
    expect(await screen.findByText('The first screen is calculated on Monday at 06:00.')).toBeInTheDocument();
  });

  it('is in Spanish for a person who reads Spanish', async () => {
    setLanguage('es');
    stubApi(routes());
    show();

    expect(await screen.findByRole('heading', { name: 'Embudo y fundamentales' })).toBeInTheDocument();
    expect(await screen.findByText(/Puesto 12 de 1\.834 en el ranking global/)).toBeInTheDocument();
    expect(screen.getByText('Un rango calculado con reglas fijas, no un precio objetivo.')).toBeInTheDocument();
    expect(screen.getByText('Saca más de sus activos que el 82 % de su sector.')).toBeInTheDocument();
  });
});
