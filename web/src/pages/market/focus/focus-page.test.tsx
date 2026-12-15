import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { useLocation } from 'react-router';
import { setLanguage } from '@/lib/i18n/language';
import { saveStoredFocus } from '@/lib/stored-focus';
import { changes, earlierRun, list, movement, run, runs, stubApi } from '@/test/focus-fixtures';
import { renderAt } from '@/test/render';
import { FocusPage } from './focus-page';

function Probe() {
  const location = useLocation();
  return <output data-testid="address">{location.pathname + location.search}</output>;
}

const page = (address: string) =>
  renderAt(
    <>
      <FocusPage />
      <Probe />
    </>,
    address
  );

const routes = (over: Record<string, unknown> = {}) => ({
  '/api/market/focus/changes': changes([
    movement({ key: 'ES0000000001', name: 'Alfa Salud', change: 'Entered', newRank: 1 }),
    movement({ key: 'ES0000000002', name: 'Beta Energía', change: 'Moved', previousRank: 7, newRank: 2 }),
    movement({
      key: 'ES0000000009',
      name: 'Zeta Deuda',
      change: 'Exited',
      previousRank: 4,
      newStage: 2,
      reason: 'Filter',
      detail: 'net-debt-ebitda'
    })
  ]),
  '/api/market/focus': list(),
  '/api/market/runs': runs(),
  ...over
});

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe('the "En el foco" page', () => {
  it('shows the list of the latest week with its notes, its data and the movements with their reasons', async () => {
    stubApi(routes());
    page('/market/focus');

    expect(await screen.findByRole('heading', { name: 'In focus', level: 1 })).toBeInTheDocument();
    const table = await screen.findByTestId('focus-table');
    expect(within(table).getByRole('columnheader', { name: 'Score' })).toBeInTheDocument();
    expect(within(table).getAllByRole('row')).toHaveLength(4); // the header and three companies
    expect(within(table).getByRole('link', { name: 'Open Alfa Salud' })).toHaveAttribute(
      'href',
      '/market/ES0000000001'
    );
    expect(screen.getByText('Screen of 14/12/2026')).toBeInTheDocument();
    expect(screen.getByText('parameters v2')).toBeInTheDocument();
    expect(screen.getByTestId('focus-data-dates')).toHaveTextContent(/Europe: accounts read .* · prices of /);
    expect(screen.getByText(/5–10 % of a portfolio/)).toBeInTheDocument();
    for (const note of [
      'General information, not advice.',
      'A list calculated with fixed rules, the same for everyone, not a recommendation.',
      'Past returns do not guarantee future ones.'
    ]) {
      expect(within(screen.getByTestId('focus-notes')).getByText(note)).toBeInTheDocument();
    }

    // The movements say why, in words, with the numbers of the run.
    const exited = await screen.findByTestId('movements-exited');
    expect(exited).toHaveTextContent(
      'Zeta Deuda left (was 4): it no longer meets: its net debt is more than 3 times its EBITDA (stopped at the step “Filters”)'
    );
    expect(screen.getByTestId('movements-entered')).toHaveTextContent('Alfa Salud entered at place 1');
    expect(screen.getByTestId('movements-moved')).toHaveTextContent('Beta Energía moved from place 7 to place 2');
  });

  it('shows the rank, the movement, the checks, the score, the range, the return, the standing, the price with its date and the analysis mark', async () => {
    stubApi(routes());
    page('/market/focus');

    const row = (await screen.findByTestId('focus-table')).querySelector('[data-key="ES0000000002"]') as HTMLElement;
    expect(row).toHaveTextContent('2');
    expect(within(row).getByText('Up 5 places')).toBeInTheDocument();
    expect(within(row).getByRole('img', { name: '1 alert, 2 warnings, 5 fine' })).toBeInTheDocument();
    expect(within(row).getByText('81,5')).toBeInTheDocument();
    expect(
      within(row).getByRole('img', { name: /Today’s price 10,00 EUR; valuation range from 8,00 EUR to 15,00 EUR/ })
    ).toBeInTheDocument();
    expect(within(row).getByText('+8,3 %')).toBeInTheDocument();
    expect(within(row).getByText(/2\/11\/2026 · 6 weeks in a row/)).toBeInTheDocument();
    expect(within(row).getByText(/12\/12\/2026/)).toBeInTheDocument();
    const withoutRange = (await screen.findByTestId('focus-table')).querySelector(
      '[data-key="ES0000000003"]'
    ) as HTMLElement;
    expect(within(withoutRange).getByText('No range')).toBeInTheDocument();
    expect(within(withoutRange).getByText('Analysed 10/12/2026')).toBeInTheDocument();
  });

  it('keeps the scope, the week and the filters in the address, and asks for exactly that', async () => {
    const calls = stubApi(routes());
    page('/market/focus?scope=sector:health,region:Europe&noAlerts=1');

    await screen.findByTestId('focus-table');
    expect(calls).toContain('/api/market/focus?scope=region%3AEurope%2Csector%3Ahealth&noAlerts=true');
    expect(screen.getByRole('button', { name: 'No alerts ⛔' })).toHaveAttribute('aria-pressed', 'true');
    expect(screen.getByRole('button', { name: 'No debt alerts' })).toHaveAttribute('aria-pressed', 'false');
    expect(screen.getByLabelText('Region')).toHaveValue('Europe');
    expect(screen.getByLabelText('Sector')).toHaveValue('health');
  });

  it('changes the scope and the filters through the address', async () => {
    const calls = stubApi(routes());
    page('/market/focus');
    await screen.findByTestId('focus-table');

    fireEvent.change(screen.getByLabelText('Region'), { target: { value: 'US' } });
    await waitFor(() => expect(screen.getByTestId('address')).toHaveTextContent('/market/focus?scope=region%3AUS'));
    fireEvent.change(screen.getByLabelText('Industry'), { target: { value: 'software' } });
    await waitFor(() =>
      expect(screen.getByTestId('address')).toHaveTextContent('scope=region%3AUS%2Cindustry%3Asoftware')
    );
    fireEvent.click(screen.getByRole('button', { name: 'No debt alerts' }));
    await waitFor(() => expect(screen.getByTestId('address')).toHaveTextContent('noDebtAlerts=1'));
    await waitFor(() =>
      expect(calls.some((call) => call.includes('noDebtAlerts=true') && call.includes('industry%3Asoftware'))).toBe(
        true
      )
    );
  });

  it('goes back and forth between weeks, and keeps the week in the address', async () => {
    const calls = stubApi(routes());
    page('/market/focus');
    await screen.findByTestId('focus-table');

    expect(screen.getByRole('button', { name: 'Next week' })).toBeDisabled();
    fireEvent.click(screen.getByRole('button', { name: 'Previous week' }));
    await waitFor(() => expect(screen.getByTestId('address')).toHaveTextContent(`run=${earlierRun.id}`));
    await waitFor(() => expect(calls.some((call) => call.includes(`run=${earlierRun.id}`))).toBe(true));

    // The newest week is "no run in the address": a link shared today does not stay on this week for ever.
    await waitFor(() => expect(screen.getByRole('button', { name: 'Next week' })).toBeEnabled());
    fireEvent.click(screen.getByRole('button', { name: 'Next week' }));
    await waitFor(() => expect(screen.getByTestId('address')).not.toHaveTextContent('run='));
    expect(run.id).not.toBe(earlierRun.id);
  });

  it('says how many are hidden by a filter, and that the ranks do not change', async () => {
    stubApi(routes({ '/api/market/focus': list({ hiddenByFilter: 3 }) }));
    page('/market/focus?noAlerts=1');

    expect(await screen.findByTestId('focus-hidden')).toHaveTextContent('3 hidden by the filter');
    expect(screen.getByTestId('focus-hidden')).toHaveTextContent('The ranks do not change');
  });

  it('numbers a list of a region with its own rank and the global one', async () => {
    stubApi(
      routes({
        '/api/market/focus': list({
          scope: 'region:Europe',
          items: [list().items[0]].map((i) => ({ ...i, rank: 1, globalRank: 12 }))
        })
      })
    );
    page('/market/focus?scope=region:Europe');

    const table = await screen.findByTestId('focus-table');
    expect(within(table).getByText('Global #12')).toBeInTheDocument();
    // In a regional list the standing is the region's.
    expect(within(table).getByText('in the list of Europe')).toBeInTheDocument();
  });

  it('says how many companies a scope has when it has fewer than a full list', async () => {
    stubApi(routes({ '/api/market/focus': list({ ranked: 3 }) }));
    page('/market/focus');

    expect(
      await screen.findByText('3 companies meet the rules in this scope (a list holds up to 30).')
    ).toBeInTheDocument();
  });

  it('says a region the funnel does not rank is not in it yet, instead of an empty table', async () => {
    stubApi(routes({ '/api/market/focus': list({ scope: 'region:Japan', items: [], ranked: 0 }) }));
    page('/market/focus?scope=region:Japan');

    expect(await screen.findByTestId('focus-unranked')).toHaveTextContent('This region does not enter the funnel yet.');
    expect(screen.getByTestId('focus-unranked')).toHaveTextContent('only US, Europe');
    expect(screen.queryByTestId('focus-table')).not.toBeInTheDocument();
  });

  it('hides the index scope while no index has members, and offers it when one has', async () => {
    stubApi(routes());
    const first = page('/market/focus');
    await screen.findByTestId('focus-table');
    expect(screen.queryByLabelText('Index')).not.toBeInTheDocument();
    first.unmount();

    stubApi(routes({ '/api/market/runs': runs({ indexKeys: ['ibex35'] }) }));
    page('/market/focus');
    expect(await screen.findByLabelText('Index')).toBeInTheDocument();
  });

  it('says the first screen comes on Monday when there is none, and that a calculation failed when it did', async () => {
    stubApi(
      routes({
        '/api/market/focus': { status: 404, body: { title: 'no-funnel-run' } },
        '/api/market/runs': runs({ runs: [], lastAttempt: null })
      })
    );
    const first = page('/market/focus');
    expect(await screen.findByText('The first screen is calculated on Monday at 06:00.')).toBeInTheDocument();
    first.unmount();

    stubApi(
      routes({
        '/api/market/focus': { status: 404, body: { title: 'no-funnel-run' } },
        '/api/market/runs': runs({ runs: [], lastAttempt: { status: 'Failed', at: '2026-12-14T05:20:00Z' } })
      })
    );
    page('/market/focus');
    expect(await screen.findByText(/The last calculation of the screen failed\. Nothing is shown/)).toBeInTheDocument();
  });

  it('keeps showing the previous screen when the latest calculation failed', async () => {
    stubApi(routes({ '/api/market/runs': runs({ lastAttempt: { status: 'Failed', at: '2026-12-15T05:20:00Z' } }) }));
    page('/market/focus');

    expect(
      await screen.findByText('The last calculation of the screen failed; the previous one is shown.')
    ).toBeInTheDocument();
    expect(await screen.findByTestId('focus-table')).toBeInTheDocument();
  });

  it('does not say the latest calculation failed about a week that was picked on purpose', async () => {
    stubApi(routes({ '/api/market/runs': runs({ lastAttempt: { status: 'Failed', at: '2026-12-15T05:20:00Z' } }) }));
    page(`/market/focus?run=${earlierRun.id}`);

    await screen.findByTestId('focus-table');
    expect(screen.queryByText(/The last calculation of the screen failed/)).not.toBeInTheDocument();
  });

  it('refuses a scope or a week that is not valid without asking the server', async () => {
    const calls = stubApi(routes());
    const first = page('/market/focus?scope=region:Mars');
    expect(await screen.findByText(/That list does not exist/)).toBeInTheDocument();
    first.unmount();
    page('/market/focus?run=../../admin');
    expect(await screen.findByText('That week does not exist. Choose one from the list.')).toBeInTheDocument();
    expect(calls.filter((call) => call.startsWith('/api/market/focus'))).toEqual([]);
  });

  it('says so when the week asked for does not exist', async () => {
    stubApi(routes({ '/api/market/focus': { status: 404, body: { title: 'run-not-found' } } }));
    page(`/market/focus?run=${earlierRun.id}`);

    expect(await screen.findByText('That week does not exist. Choose one from the list.')).toBeInTheDocument();
  });

  it('follows the language of the person', async () => {
    setLanguage('es');
    stubApi(routes());
    page('/market/focus');

    expect(await screen.findByRole('heading', { name: 'En el foco', level: 1 })).toBeInTheDocument();
    expect(await screen.findByText('Embudo del 14/12/2026')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Sin alertas ⛔' })).toBeInTheDocument();
    expect(await screen.findByTestId('movements-exited')).toHaveTextContent(
      'ya no cumple: su deuda neta es superior a 3 veces su EBITDA'
    );
  });
});

describe('offline', () => {
  it('shows the last list that was loaded, with its date, and says it is old', async () => {
    saveStoredFocus(
      'region:Europe',
      list({ scope: 'region:Europe', items: [list().items[2]] }),
      new Date('2026-12-14T09:00:00Z')
    );
    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false);
    stubApi({});
    page('/market/focus');

    expect(
      await screen.findByText('You are offline. This is the last list you loaded, on 14/12/2026.')
    ).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Europe' })).toBeInTheDocument();
    expect(within(screen.getByTestId('focus-table')).getByText('Gamma Sin Rango')).toBeInTheDocument();
  });

  it('never stores the family’s analysis mark, and says there is nothing when nothing was stored', async () => {
    saveStoredFocus('global', list());
    const stored = JSON.parse(localStorage.getItem('mottainai.market.focus.last')!) as {
      list: { items: { analysis: unknown }[] };
    };
    expect(stored.list.items.every((item) => item.analysis === null)).toBe(true);

    localStorage.clear();
    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false);
    stubApi({});
    page('/market/focus');
    expect(
      await screen.findByText('You are offline and there is no list stored on this device yet.')
    ).toBeInTheDocument();
  });

  it('does not keep a list the check filters have cut, and drops a copy written by another version', async () => {
    stubApi(routes());
    const first = page('/market/focus?noAlerts=1');
    await screen.findByTestId('focus-table');
    expect(localStorage.getItem('mottainai.market.focus.last')).toBeNull();
    first.unmount();

    localStorage.setItem(
      'mottainai.market.focus.last',
      JSON.stringify({ scope: 'global', loadedAt: '2026-12-14T09:00:00Z', list: { items: [], run } })
    );
    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false);
    stubApi({});
    page('/market/focus');
    expect(
      await screen.findByText('You are offline and there is no list stored on this device yet.')
    ).toBeInTheDocument();
  });

  it('stores each list that loads, for the next time', async () => {
    stubApi(routes());
    page('/market/focus?scope=region:Europe');
    await screen.findByTestId('focus-table');

    await waitFor(() =>
      expect(JSON.parse(localStorage.getItem('mottainai.market.focus.last') ?? 'null')?.scope).toBe('region:Europe')
    );
  });
});
