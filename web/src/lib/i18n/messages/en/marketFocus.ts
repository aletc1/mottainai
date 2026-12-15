import type { QuotedText } from '@/pages/market/focus/quoted-text';

/**
 * "En el foco" (INV-8): the weekly lists, their movements, the funnel block of a stock and the explorer's filters. General information from fixed rules, never advice: no text here says what to do
 * with money, and the sentences that quote a number take it from the run's own parameters.
 */
export const focus = {
  tabs: { label: 'Market sections', explore: 'Explore', focus: 'In focus' },
  title: 'In focus',
  lead: 'Every Monday a screen with fixed rules, the same for everyone, ranks the companies it can evaluate. Each list shows the best of its scope.',
  coreSatellite:
    'Reminder: many guides keep individual stocks to 5–10 % of a portfolio, the “satellite”, around a diversified core.',
  fixedNotes: [
    'General information, not advice.',
    'A list calculated with fixed rules, the same for everyone, not a recommendation.',
    'Past returns do not guarantee future ones.'
  ],
  regions: {
    US: 'US',
    Europe: 'Europe',
    Japan: 'Japan',
    AsiaPacific: 'Asia-Pacific',
    Canada: 'Canada',
    Other: 'Other'
  } as Record<string, string>,
  scope: {
    label: 'Scope of the list',
    global: 'Global',
    region: 'Region',
    sector: 'Sector',
    industry: 'Industry',
    index: 'Index',
    allRegions: 'All regions',
    allSectors: 'All sectors',
    allIndustries: 'All industries',
    noIndex: 'No index',
    name: (parts: string[]) => parts.join(' · '),
    invalid: 'That list does not exist. Choose a scope from the selectors.',
    unranked: 'This region does not enter the funnel yet.',
    unrankedHint: (ranked: string) => `The screen ranks only ${ranked} for now.`,
    fewer: (n: number, size: number) => `${n} companies meet the rules in this scope (a list holds up to ${size}).`,
    empty: 'No company is ranked in this scope this week.'
  },
  week: {
    label: 'Week',
    runOf: (date: string) => `Screen of ${date}`,
    previous: 'Previous week',
    next: 'Next week',
    pick: 'Choose a week',
    option: (date: string, version: number) => `${date} · parameters v${version}`,
    version: (version: number) => `parameters v${version}`,
    regionData: (region: string, accounts: string, prices: string) =>
      `${region}: accounts read ${accounts} · prices of ${prices}`,
    range: (oldest: string, newest: string) => (oldest === newest ? oldest : `${oldest}–${newest}`),
    explainLabel: 'What is this screen?',
    explain: [
      'A code applies the same rules every week to the companies it has stored accounts and prices for, and ranks them by a score from 0 to 100.',
      'The list shows the best of the scope. It is the same for everyone and does not know who is reading it or what they own.',
      'It is general information: a ranking from fixed rules, not a recommendation.'
    ],
    howLink: 'How it is calculated'
  },
  how: {
    title: 'How the screen is calculated',
    intro:
      'Once a week the same five steps are applied to every company, in this order. A company stops at the first step it does not pass, and the page says which.',
    stages: (q: QuotedText) => [
      {
        name: 'Universe',
        text: `Ordinary shares of the ranked regions, with a recent price (at most ${q.priceDays} days old), a market value of at least ${q.cap}, at least ${q.minYears} years of accounts and a sector.`
      },
      {
        name: 'Exclusions',
        text: `Banks, insurers, other financial companies and property investment companies are left out, and so are companies whose latest accounts are more than ${q.months} months old.`
      },
      {
        name: 'Filters',
        text: `Free cash flow positive in most of the recent years, net debt of at most ${q.debt} times EBITDA, and a share count that grows at most ${q.growth} a year over ${q.shareYears} years.`
      },
      {
        name: 'Quality',
        text: 'How much operating income the company makes from its assets, compared with the other companies of its sector.'
      },
      {
        name: 'Price',
        text: 'Free cash flow against market value, and enterprise value against EBITDA, compared with its sector. The score is the mean of the quality and the price percentiles, from 0 to 100.'
      }
    ],
    lists: (q: QuotedText) =>
      `A list holds the best ${q.focusSize} of its scope; the global list takes at most ${q.perSector} companies of one sector. The valuation range is a range from fixed rules, not a forecast: earnings per share in ${q.valuationYears} years times an exit price-to-earnings, discounted at ${q.discount} a year.`
  },
  filters: {
    label: 'Filters',
    noAlerts: 'No alerts ⛔',
    noDebtAlerts: 'No debt alerts',
    hidden: (n: number) => `${n} hidden by the filter`,
    hiddenHint: 'The ranks do not change: the companies that are hidden keep their place.'
  },
  list: {
    caption: (scope: string, date: string) => `Companies in focus: ${scope}, screen of ${date}`,
    rank: 'Rank',
    move: 'Move',
    company: 'Company',
    where: 'Region and sector',
    checks: 'Checks',
    score: 'Score',
    range: 'Price against the valuation range',
    implied: 'Implied return',
    since: 'In focus since',
    price: 'Price',
    globalRank: (n: number) => `Global #${n}`,
    up: (n: number) => `↑ ${n}`,
    down: (n: number) => `↓ ${n}`,
    new: 'New',
    same: '=',
    upWords: (n: number) => `Up ${n} ${n === 1 ? 'place' : 'places'}`,
    downWords: (n: number) => `Down ${n} ${n === 1 ? 'place' : 'places'}`,
    newWords: 'New in the list',
    sameWords: 'Same place as last week',
    sinceGlobal: 'in the global list',
    sinceRegion: (region: string) => `in the list of ${region}`,
    sinceLine: (date: string, weeks: number) => `${date} · ${weeks} ${weeks === 1 ? 'week' : 'weeks'} in a row`,
    noSince: 'Not in the list before',
    scoreInfo:
      'The score goes from 0 to 100: the mean of how the company compares with its sector on quality and on price. It ranks companies with fixed rules and does not judge any of them.',
    scoreFigures: (quality: string, price: string) => `quality ${quality} · price ${price}`,
    scoreLabel: 'How the score is made',
    priceOn: (price: string, date: string) => `${price} · ${date}`,
    priceUnknownDate: (price: string) => `${price}`,
    checksCounts: (alerts: number, warnings: number, ok: number) =>
      `${alerts} ${alerts === 1 ? 'alert' : 'alerts'}, ${warnings} ${warnings === 1 ? 'warning' : 'warnings'}, ${ok} fine`,
    noChecks: 'No checks yet',
    open: (name: string) => `Open ${name}`,
    noRange: 'No range',
    noReturn: '—'
  },
  bar: {
    label: (price: string, low: string, base: string, high: string, position: string) =>
      `Today’s price ${price}; valuation range from ${low} to ${high}, base ${base}. ${position}`,
    noPrice: (low: string, base: string, high: string) => `Valuation range from ${low} to ${high}, base ${base}.`,
    below: 'The price is below the lowest value of the range.',
    within: 'The price is inside the range.',
    above: 'The price is above the highest value of the range.',
    reasons: {
      'no-eps': 'Earnings per share are missing, so there is no range.',
      'negative-eps': 'Earnings per share are negative, so there is no range.',
      'few-eps-years': (q: QuotedText) => `Fewer than ${q.minEpsYears} years of earnings, so there is no range.`,
      'growth-unmeasurable': 'Its earnings growth cannot be measured with the years available, so there is no range.',
      'no-price': 'There is no recent price, so there is no range.',
      'no-exit-pe': 'There is no price-to-earnings to value it with, so there is no range.',
      'stopped-before-valuation': 'The screen stopped before it could calculate a range.'
    } as Record<string, string | ((q: QuotedText) => string)>
  },
  movements: {
    title: 'Movements of the week',
    previous: (date: string) => `Compared with the screen of ${date}.`,
    first: 'This is the first screen, so every company in the list is new.',
    none: 'No company entered, left or moved in this scope.',
    entered: 'Entered',
    exited: 'Left',
    biggest: 'Biggest moves',
    enteredLine: (rank: number) => `entered at place ${rank}`,
    movedLine: (from: number, to: number) => `moved from place ${from} to place ${to}`,
    exitedLine: (previous: number | null, now: number | null, why: string) =>
      `${previous === null ? 'left' : `left (was ${previous}${now === null ? '' : `, now ${now}`})`}: ${why}`,
    stage: (stage: string) => `stopped at the step “${stage}”`,
    paramsNote: 'The screen’s parameters changed since the previous screen, so every movement of this week says so.',
    storedNote: 'Stored with the screen.',
    computedNote: 'Worked out from the two screens.'
  },
  stages: ['Universe', 'Exclusions', 'Filters', 'Quality', 'Price', 'Scored'],
  reasons: {
    score: 'its score fell',
    scoreMoved: 'its score, or the others’, changed',
    sectorCap: (q: QuotedText) => `the limit of ${q.perSector} companies per sector left it out`,
    leftScope: 'it is no longer in this scope',
    notEvaluated: 'the screen did not evaluate it this week',
    params: 'the screen’s parameters changed',
    paramsAnd: (inner: string) => `the screen’s parameters changed (${inner})`,
    failsFilter: (condition: string) => `it no longer meets: ${condition}`,
    failsFilterNow: (condition: string) => `it does not meet: ${condition}`,
    missingData: (what: string) => `missing data: ${what}`,
    unknown: 'the screen changed its mind about it',
    conditions: {
      inactive: 'the asset is not active',
      'security-type': 'it is not an ordinary share (it is a receipt, a fund or a preference line)',
      'shell-company': 'it is a shell company',
      region: 'its region is not ranked',
      'share-class': 'it is another share class of a company already counted',
      'min-market-cap': (q: QuotedText) => `its market value is below ${q.cap}`,
      'excluded-financial': 'it is a bank, an insurer or another financial company, which the screen leaves out',
      'excluded-reit': 'it is a property investment company, which the screen leaves out',
      'stale-accounts': (q: QuotedText) => `its latest accounts are more than ${q.months} months old`,
      'fcf-positive': 'its free cash flow was not positive often enough in recent years',
      'net-debt-ebitda': (q: QuotedText) => `its net debt is more than ${q.debt} times its EBITDA`,
      dilution: (q: QuotedText) => `its share count grows more than ${q.growth} a year`
    } as Record<string, string | ((q: QuotedText) => string)>,
    missing: {
      'no-symbol': 'a price symbol',
      'no-market-cap': 'its market value',
      'no-price': 'a recent price',
      'stale-price': (q: QuotedText) => `a price from the last ${q.priceDays} days`,
      'few-years': (q: QuotedText) => `${q.minYears} years of accounts`,
      'no-sector': 'its sector',
      'free-cash-flow': 'free cash flow',
      'net-debt': 'net debt',
      ebitda: 'EBITDA',
      shares: 'its share count',
      'operating-income': 'operating income',
      'total-assets': 'total assets',
      fx: 'an exchange rate for its accounts'
    } as Record<string, string | ((q: QuotedText) => string)>
  },
  states: {
    loading: 'Loading the list…',
    firstRun: 'The first screen is calculated on Monday at 06:00.',
    failed: 'The last calculation of the screen failed. Nothing is shown until the next one succeeds.',
    failedWithPrevious: 'The last calculation of the screen failed; the previous one is shown.',
    runNotFound: 'That week does not exist. Choose one from the list.',
    offline: (loaded: string) => `You are offline. This is the last list you loaded, on ${loaded}.`,
    offlineNone: 'You are offline and there is no list stored on this device yet.',
    loadedOn: (date: string) => `loaded on ${date}`
  },
  block: {
    title: 'Funnel and fundamentals',
    info: 'Where this stock stands in the weekly screen: its place among the companies it ranks, why, and a valuation range calculated with fixed rules. It is general information, not a recommendation.',
    loading: 'Loading the funnel…',
    failed: 'The funnel could not be loaded.',
    source: (date: string, version: number) => `weekly screen of ${date} · parameters v${version}`,
    unranked: 'This region does not enter the funnel yet.',
    unrankedHint:
      'The screen does not rank this stock’s region, so it has no rank or valuation range. Its accounts are in the annual accounts block.',
    notEvaluated: 'The latest screen did not evaluate this stock.',
    standing: 'Where it stands this week',
    rankOf: (rank: number, total: string) => `Place ${rank} of ${total} in the global ranking`,
    rankNoTotal: (rank: number) => `Place ${rank} in the global ranking`,
    inFocusGlobal: (since: string, weeks: string) => `in the global focus list since ${since} (${weeks})`,
    inFocusRegion: (region: string, since: string, weeks: string) =>
      `in the focus list of ${region} since ${since} (${weeks})`,
    weeks: (n: number) => `${n} ${n === 1 ? 'week' : 'weeks'} in a row`,
    notInFocus: 'It is not in the focus lists this week.',
    notRanked: (why: string) => `Not in the ranking: ${why}`,
    dataSource: (source: string) => `Looked for in ${source}, which has no figure for it.`,
    stoppedAt: (stage: string) => `It stopped at the step “${stage}”.`,
    timesEntered: (n: number) => `It has entered the global list ${n} ${n === 1 ? 'time' : 'times'}.`,
    why: 'Why',
    peersSector: 'its sector',
    peersAll: 'all the companies',
    peersAllNote: 'Its sector had too few companies, so it is compared with all the companies.',
    quality: (pct: string, peers: string) => `Earns more from its assets than ${pct} % of ${peers}.`,
    fcfYield: (pct: string, peers: string) =>
      `Free cash flow against its market value above that of ${pct} % of ${peers}.`,
    evEbitda: (pct: string, peers: string) => `Cheaper against its EBITDA than ${pct} % of ${peers}.`,
    ratios: 'The figures behind it',
    ratiosCaption: 'Ratios used by the screen, with their fiscal year, currency and source',
    ratio: 'Figure',
    value: 'Value',
    detail: 'Fiscal year and source',
    ratioNames: {
      quality: 'Operating income over total assets',
      fcfYield: 'Free cash flow over market value',
      evEbitda: 'Enterprise value over EBITDA',
      netDebtEbitda: 'Net debt over EBITDA',
      shareGrowth: 'Yearly growth of the share count',
      pe: 'Price over earnings'
    } as Record<string, string>,
    figureLine: (year: string, currency: string, source: string) =>
      [year, currency, source].filter(Boolean).join(' · '),
    bases: {
      reported: 'as reported',
      'operating-cash-flow-minus-capex': 'derived: operating cash flow minus capital spending',
      'operating-income-plus-depreciation': 'derived: operating income plus depreciation',
      'total-debt-minus-cash': 'derived: total debt minus cash',
      diluted: 'diluted share count',
      outstanding: 'shares outstanding (not the diluted count)',
      'net-income-per-share-diluted': 'inferred: net income over diluted shares',
      'net-income-per-share-outstanding': 'inferred: net income over shares outstanding (not the diluted figure)'
    } as Record<string, string>,
    range: 'Valuation range',
    rangeNote: 'A range calculated with fixed rules, not a target price.',
    rangeInfo: (q: QuotedText) =>
      `Earnings per share are grown for ${q.valuationYears} years at the company’s own growth (kept between fixed limits), multiplied by an exit price-to-earnings and discounted at ${q.discount} a year. The low, base and high values use slower, equal and faster growth and the quartiles of the price-to-earnings. The implied return is the yearly rate that takes today’s price to the base value in ${q.valuationYears} years, plus the dividend yield when known.`,
    rangeInfoLabel: 'How the range is calculated',
    low: 'Low',
    base: 'Base',
    high: 'High',
    implied: (value: string) => `Implied return: ${value} a year`,
    peSource: {
      own: 'exit price-to-earnings from its own history',
      sector: 'exit price-to-earnings from its sector'
    } as Record<string, string>,
    currencyNote: (accounts: string) => `Figures in ${accounts}, the currency of its accounts.`,
    noRange: 'No range',
    path: 'Its path',
    pathNote: 'Its global rank in the latest screens. A gap is a week in which it was not ranked.',
    pathSummary: (n: number, best: number, worst: number) =>
      `Ranked in ${n} of the latest screens, between place ${best} and place ${worst}.`,
    pathNone: 'It has not been ranked in the latest screens.',
    pathTitle: 'Global rank in the latest screens',
    pathTable: 'Rank in each screen',
    pathDate: 'Screen',
    pathRank: 'Rank',
    pathNoRank: 'Not ranked',
    seeList: 'See the list'
  },
  explorer: {
    filters: 'Filters',
    openFilters: (n: number) => (n > 0 ? `Filters (${n})` : 'Filters'),
    sheetTitle: 'Filter the explorer',
    done: 'Done',
    clear: 'Clear filters',
    region: 'Region',
    sector: 'Sector',
    industry: 'Industry',
    allRegions: 'All regions',
    allSectors: 'All sectors',
    allIndustries: 'All industries',
    inFocus: 'In focus this week',
    screen: 'Meets the initial screen',
    noAlerts: 'No alerts ⛔',
    noDebtAlerts: 'No debt alerts',
    stocksOnly:
      'Region, sector, industry, “in focus” and the initial screen only apply to stocks: the other types drop to zero.',
    screenBadge: (s: { met: number; notMet: number; noData: number; notApplicable: number }) =>
      `Initial screen · ${s.met}/${s.met + s.notMet + s.noData + s.notApplicable}`,
    screenBadgeLabel: (s: { met: number; notMet: number; noData: number; notApplicable: number }) =>
      `Initial screen: ${s.met} met, ${s.notMet} not met, ${s.noData} without data${s.notApplicable > 0 ? `, ${s.notApplicable} not applicable` : ''}`,
    focusBadge: (rank: number) => `In focus · #${rank}`,
    focusBadgeLabel: (rank: number) => `In focus this week, place ${rank}`
  }
};
