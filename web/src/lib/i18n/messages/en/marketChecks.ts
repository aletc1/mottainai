import type { CheckFacts } from '@/pages/market/checks/check-facts';
import { checklist } from './marketChecklist';

/** "6 fine · 2 without data · 1 does not apply": the counts apart, never summed. */
function collapsedCounts(ok: number, noData: number, notApplicable: number) {
  return [
    ...(ok > 0 ? [`${ok} fine`] : []),
    ...(noData > 0 ? [`${noData} without data`] : []),
    ...(notApplicable > 0 ? [`${notApplicable} ${notApplicable === 1 ? 'does' : 'do'} not apply`] : [])
  ].join(' · ');
}

/** The warning checks of a stock (INV-7): general information computed by fixed rules, never a verdict. */
export const checks = {
  checklist,
  title: 'Checks',
  info: 'Short checks, in plain words, that a code computes the same way for every stock from stored data: is it expensive, is it a good business, can it handle its debt, is it risky and is the data reliable. They only count how many are fine, warnings or alerts: there is no overall grade, and they are general information about the stock.',
  summary: (alerts: number, warnings: number, ok: number, noData: number) =>
    [
      `${alerts} ${alerts === 1 ? 'alert' : 'alerts'}`,
      `${warnings} ${warnings === 1 ? 'warning' : 'warnings'}`,
      `${ok} fine`,
      ...(noData > 0 ? [`${noData} no data`] : [])
    ].join(' · '),
  computed: (date: string) => `computed ${date}`,
  version: (version: number) => `thresholds v${version}`,
  weeklyRun: (date: string) => `weekly screen of ${date}`,
  loading: 'Loading the checks…',
  failed: 'The checks could not be loaded.',
  empty: 'There are no checks for this stock yet.',
  none: 'No checks computed.',
  whyShow: 'Why does it matter?',
  /** Fine and no-data lines are folded away by default; the two are always counted apart, since a missing figure is never a good one. */
  showCollapsed: (ok: number, noData: number, notApplicable: number) =>
    `Show ${collapsedCounts(ok, noData, notApplicable)}`,
  hideCollapsed: 'Hide them',
  collapsedInQuestion: (ok: number, noData: number, notApplicable: number) =>
    `Hidden: ${collapsedCounts(ok, noData, notApplicable)}`,
  seeFigure: 'See where the figure comes from',
  fixedNotes: ['General information, not advice.', 'Past returns do not guarantee future ones.'],
  admin: {
    title: 'Checks',
    description:
      'Fixed thresholds for the plain-language checks of every stock. A change of any value raises the version; the checks are recomputed every night and after each weekly funnel run.',
    refresh: 'Run the checks',
    version: (version: number | null, hash: string) => `Thresholds version ${version ?? '—'} (${hash})`,
    unpublished: 'These thresholds have not been published by a run yet.',
    thresholds: 'Thresholds',
    thresholdsCaption: 'Every threshold of the checks and its current value',
    name: 'Name',
    value: 'Value',
    reference: {
      title: 'Risk-free reference',
      description:
        'The yield of a risk-free asset (for example the 12-month Treasury bill) that the implied return is compared with. Without it the return is only compared with 9 %.',
      current: (rate: string, label: string, date: string) => `Now: ${rate} (${label}, ${date}).`,
      none: 'Not set.',
      rate: 'Yield (% a year)',
      label: 'Source or name',
      asOf: 'As of',
      save: 'Set reference',
      saved: 'Saved.',
      previous: 'Earlier values'
    },
    runs: {
      title: 'Latest runs',
      caption: 'The latest runs of the checks',
      none: 'No run yet.',
      asOf: 'As of',
      version: 'Version',
      evaluated: 'Stocks',
      changed: 'Changed',
      duration: 'Seconds'
    },
    counts: {
      title: 'Stocks per check and level',
      caption: 'Number of stocks at each level, per check',
      region: 'Region',
      allRegions: 'All regions',
      check: 'Check',
      none: 'Nothing computed yet.'
    },
    noData: {
      title: 'Where data is missing most',
      caption: 'Reasons for “No data”, per check',
      reason: 'Reason',
      count: 'Stocks',
      none: 'No stock lacks data.',
      stock: 'Stock',
      stocksTitle: 'Stocks with most checks without data',
      checks: 'Checks'
    }
  },
  questions: {
    expensive: 'Is it expensive?',
    business: 'Is it a good business?',
    growth: 'Is it growing?',
    debt: 'Can it handle its debt?',
    risk: 'Is it risky?',
    data: 'Is the data reliable?'
  },
  levels: {
    Ok: 'Fine',
    Warn: 'Warning',
    Alert: 'Alert',
    Info: 'For information',
    NoData: 'No data',
    NotApplicable: 'Does not apply'
  },
  notApplicable: (reason: string | null): string =>
    reason === 'financial'
      ? 'Does not apply to banks and insurers: their cash flow, margins and debt are not comparable with other companies’.'
      : 'Does not apply to this company.',
  reference: {
    set: (rate: string, label: string, date: string) => `Risk-free reference: ${rate} (${label}, ${date}).`,
    notSet: 'The risk-free reference is not set, so the return is only compared with 9 %.'
  },
  reason: (reason: string | null, rule: (rule: string) => string) => {
    const direct: Record<string, string> = {
      'no-funnel-region': 'No data: this region does not enter the weekly screen yet.',
      'not-evaluated': 'No data: the weekly screen has not evaluated this stock.',
      'no-price': 'No data: there is no price to compare with.',
      'no-accounts': 'No data: no annual accounts are stored.',
      'no-eps': 'No data: earnings per share are not available.',
      'negative-eps': 'No data: earnings per share are negative, so there is no price-to-earnings ratio.',
      'no-history': 'No data: the price history has not been loaded yet.',
      'few-pe-points': 'No data: fewer than three years with both earnings and a stored price.',
      'few-years': 'No data: too few years of accounts.',
      'no-revenue': 'No data: this source gives no revenue.',
      'no-quality': 'No data: the weekly screen has no profitability figure for it.',
      'no-net-debt': 'No data: net debt is not available.',
      'no-ebitda': 'No data: EBITDA is not available.',
      'no-shares': 'No data: there is no comparable share count for both years.',
      'no-dividend-data': 'No data: dividends paid are not available.',
      'no-fcf': 'No data: free cash flow is not available.',
      'few-region-peers': 'No data: too few stocks of its region with stored history to compare with.',
      'no-equity': 'No data: shareholders’ equity is not available.',
      'negative-equity': 'No data: shareholders’ equity is not positive, so a return over it would mislead.',
      'no-operating-income': 'No data: operating income is not available.',
      'no-net-income': 'No data: net profit is not available.',
      'invested-capital-not-positive': 'No data: invested capital (equity plus net debt) is not positive.',
      'non-positive-base': 'No data: the first year of the series is not positive, so there is no growth rate.',
      'growth-not-positive': 'No data: earnings per share have not grown, so there is no PEG.',
      'fcf-not-positive': 'No data: free cash flow is not positive.',
      'no-interest-expense': 'No data: interest paid is not available.',
      'no-market-cap': 'No data: the market capitalisation is not available.',
      'no-fx': 'No data: there is no exchange rate to convert it to US dollars.',
      'no-figure': 'No data: the figure it rests on is not available.'
    };
    const valuation: Record<string, string> = {
      'no-eps': 'earnings per share are not available',
      'negative-eps': 'earnings per share are negative',
      'few-eps-years': 'too few years of earnings',
      'growth-unmeasurable': 'earnings growth cannot be measured',
      'no-price': 'there is no price',
      'no-exit-pe': 'no price-to-earnings reference',
      fx: 'no exchange rate'
    };
    const [head, rest] = (reason ?? '').split(/:(.*)/s);
    if (head === 'not-in-funnel') return `No data: the weekly screen left it out (${rule(rest)}).`;
    if (head === 'no-valuation') return `No data: there is no valuation range (${valuation[rest] ?? rest}).`;
    return direct[head] ?? 'No data.';
  },
  origin: {
    title: 'Where the data comes from',
    note: (note: string, names: (key: string) => string) => {
      const figures: Record<string, string> = {
        ebitda: 'EBITDA',
        freeCashFlow: 'free cash flow',
        netDebt: 'net debt',
        dividendsPaid: 'dividends paid',
        operatingIncome: 'operating income',
        revenue: 'revenue',
        epsDiluted: 'earnings per share',
        dilutedShares: 'the share count'
      };
      const flags: Record<string, string> = {
        derived: 'was built from other figures',
        inferred: 'was inferred (a missing figure counted as zero)',
        'depreciation-only': 'uses depreciation only',
        fallback: 'comes from a fallback concept of the report',
        'ifrs18-break': 'changes definition with IFRS 18'
      };
      if (note === 'personal-use-source')
        return 'The accounts come from a personal-use source (Yahoo Finance), not from an official filing.';
      if (note === 'sector:draft-map')
        return 'The sector comes from Yahoo’s labels through a draft map, so its peers may be wrong.';
      if (note === 'sector:manual') return 'The sector was corrected by hand.';
      if (note === 'sector:wikidata') return 'The sector comes from Wikidata, the least reliable source.';
      if (note.startsWith('not-enough-data:'))
        return `Not enough data for “${names(note.slice('not-enough-data:'.length))}”.`;
      if (note.startsWith('figure:')) {
        const [, figure, flag] = note.split(':');
        return `The figure “${figures[figure] ?? figure}” ${flags[flag] ?? flag}.`;
      }
      return note;
    }
  },
  order: {
    title: 'Before you place an order',
    closed: (f: CheckFacts) =>
      `The ${f.s.market} market is closed now: an order placed now waits for the opening (${f.moment(f.s.opens, f.s.zone)}). A limit order sets the price you accept.`,
    break: (f: CheckFacts) =>
      `The ${f.s.market} market is at its lunch break until ${f.moment(f.s.reopens, f.s.zone)}: an order placed now waits for it to reopen.`,
    edge: (f: CheckFacts) =>
      f.s.edge === 'opening'
        ? `It is within the first ${f.n.minutes} minutes of the session: prices are usually less stable.`
        : `It is within the last ${f.n.minutes} minutes of the session: prices are usually less stable.`,
    unavailable: (f: CheckFacts) => `Trading hours not available${f.s.market ? ` for ${f.s.market}` : ''}.`,
    coreSatellite: (f: CheckFacts) =>
      `Reminder: many guides keep individual stocks to ${f.num(f.n.min, 0)}–${f.num(f.n.max, 0)} % of a portfolio, the “satellite”, around a diversified core.`
  },
  lines: {
    'price-vs-range': {
      name: 'Price against the valuation range',
      sentence: (f: CheckFacts) => {
        if (f.level === 'NoData') return '';
        const currency = f.s.currency;
        if (f.level === 'Ok')
          return `The price (${f.money(f.n.price, currency)}) is below the base value of the valuation range (${f.money(f.n.base, currency)}).`;
        if (f.level === 'Warn')
          return `The price (${f.money(f.n.price, currency)}) is above the base value (${f.money(f.n.base, currency)}) but within the optimistic scenario (${f.money(f.n.optimistic, currency)}).`;
        return `The price (${f.money(f.n.price, currency)}) is above even the optimistic scenario (${f.money(f.n.optimistic, currency)}).`;
      },
      why: 'The valuation range comes from fixed rules (earnings per share in five years times a price-to-earnings multiple, discounted at 9 % a year) and is not a forecast. A price above the base value means the market already pays more than the rules’ central case.'
    },
    'implied-return': {
      name: 'Implied return at today’s price',
      sentence: (f: CheckFacts) => {
        const value = f.pct(f.n.value);
        if (f.level === 'Ok')
          return `At this price the implied return is ${value} a year, at least ${f.pct(f.n.good, 0)}.`;
        if (f.n.reference === undefined)
          return `At this price the implied return is ${value} a year, below ${f.pct(f.n.good, 0)}.`;
        const reference = `${f.pct(f.n.reference)}, ${f.s.referenceLabel}, ${f.date(f.s.referenceDate)}`;
        return f.level === 'Warn'
          ? `At this price the implied return is ${value} a year: below ${f.pct(f.n.good, 0)} but above the risk-free reference (${reference}).`
          : `At this price the implied return is ${value} a year, less than the risk-free reference (${reference}).`;
      },
      why: 'The implied return is the yearly rate that would take today’s price to the base scenario’s value in five years, plus the dividend yield. Comparing it with a risk-free reference, such as Treasury bills, shows what the extra risk of owning a stock has to be paid with.'
    },
    'pe-vs-history': {
      name: 'Price-to-earnings against its own average',
      sentence: (f: CheckFacts) => {
        const where = `${f.num(f.n.current)} against an average of ${f.num(f.n.average)} over ${f.n.points} years (${f.s.firstYear}–${f.s.lastYear})`;
        if (f.level === 'Ok') return `The price-to-earnings ratio is at or below its own average: ${where}.`;
        if (f.level === 'Warn')
          return `The price-to-earnings ratio is above its own average, by no more than ${f.pct(f.n.aboveWarn, 0)}: ${where}.`;
        return `The price-to-earnings ratio is more than ${f.pct(f.n.aboveWarn, 0)} above its own average: ${where}.`;
      },
      why: 'The price-to-earnings ratio (P/E) is the price divided by the earnings per share of a year. A company often trades near its own historical average, so a P/E well above it means the price has run ahead of earnings.'
    },
    'fcf-years': {
      name: 'Years with positive free cash flow',
      sentence: (f: CheckFacts) =>
        f.level === 'Alert'
          ? `It generated free cash flow in only ${f.n.positive} of the last ${f.n.known} years.`
          : `It generated free cash flow in ${f.n.positive} of the last ${f.n.known} years.`,
      why: 'Free cash flow is the cash left after running the business and investing in it. A company that generates it in most years can pay its debts and dividends without borrowing.'
    },
    'margin-trend': {
      name: 'Operating margin trend',
      sentence: (f: CheckFacts) =>
        f.level === 'Ok'
          ? `The operating margin is stable or rising (${f.pct(f.n.latest)} in ${f.s.lastYear}).`
          : f.level === 'Warn'
            ? `The operating margin has fallen ${f.n.falls} years in a row (${f.pct(f.n.latest)} in ${f.s.lastYear}; warning from ${f.n.warn}).`
            : `The operating margin has fallen ${f.n.falls} years in a row or more (${f.pct(f.n.latest)} in ${f.s.lastYear}; alert from ${f.n.alert}).`,
      why: 'The operating margin is operating income divided by revenue: how much of each euro sold is left after the costs of running the business. Several falls in a row can mean rising costs or weaker pricing power.'
    },
    'quality-vs-sector': {
      name: 'Profitability against its sector',
      sentence: (f: CheckFacts) => {
        const p = f.num(f.n.percentile, 0);
        const peers = f.s.peers === 'all' ? ' (compared with all companies: its sector is too small)' : '';
        if (f.level === 'Ok') return `Its profitability is in the better half of its sector (percentile ${p})${peers}.`;
        if (f.level === 'Info')
          return `Its profitability is around the average of its sector (percentile ${p})${peers}.`;
        if (f.level === 'Warn')
          return `Its profitability is in the lower third of its sector (percentile ${p})${peers}.`;
        return `Its profitability is among the lowest tenth of its sector (percentile ${p})${peers}.`;
      },
      why: 'Profitability here is operating income over total assets, ranked as a percentile within the company’s sector (100 is the best). It compares companies that face similar economics: a low percentile means peers earn more from the same assets.'
    },
    'net-debt-ebitda': {
      name: 'Net debt over EBITDA',
      sentence: (f: CheckFacts) => {
        if (f.reason === 'net-cash') return `It has more cash than debt (net cash, ${f.s.year}).`;
        if (f.reason === 'ebitda-not-positive')
          return `It has net debt and its operating profit (EBITDA) is not positive (${f.s.year}).`;
        const when = `warning from ${f.num(f.n.warn, 0)}, alert above ${f.num(f.n.alert, 0)}`;
        return `Its debt equals ${f.num(f.n.ratio)} years of operating profit, ${f.s.year} (${when}).`;
      },
      why: 'Net debt over EBITDA is how many years of operating profit (before depreciation) it would take to repay the debt after using the cash. The higher it is, the less room the company has if profits fall or interest rates rise.'
    },
    dilution: {
      name: 'New shares issued',
      sentence: (f: CheckFacts) =>
        `The number of shares ${f.n.growth < 0 ? 'fell' : 'grew'} ${f.pct(Math.abs(f.n.growth))} a year over the last ${f.n.years} years (warning from ${f.pct(f.n.warn, 0)}, alert above ${f.pct(f.n.alert, 0)}).`,
      why: 'Dilution is the yearly growth in the number of shares. When a company issues new shares, each existing share becomes a smaller slice of the company.'
    },
    payout: {
      name: 'Dividend against free cash flow',
      sentence: (f: CheckFacts) => {
        if (f.reason === 'no-dividend') return `It paid no dividend in ${f.s.year}.`;
        if (f.reason === 'fcf-not-positive')
          return `It paid a dividend in ${f.s.year} with free cash flow that was not positive.`;
        return f.level === 'Alert'
          ? `It paid more than it generated: ${f.pct(f.n.payout, 0)} of its free cash flow went to dividends in ${f.s.year}.`
          : `It paid ${f.pct(f.n.payout, 0)} of its free cash flow as dividends in ${f.s.year} (warning from ${f.pct(f.n.warn, 0)}).`;
      },
      why: 'The payout ratio is the dividend paid divided by free cash flow. Above 100 % the company pays out more than it generates, which has to be financed with debt, cash reserves or lower investment.'
    },
    'max-drawdown': {
      name: 'Largest fall',
      sentence: (f: CheckFacts) =>
        `In the ${f.num(f.n.years)} years of stored history it fell as much as ${f.pct(Math.abs(f.n.drawdown), 0)} from a peak. Could you watch your investment fall like that without selling?`,
      why: 'The maximum drawdown is the largest fall from a peak to a later low in up to ten years. It shows how bad the worst stretch was, and whether a similar one could be sat through.'
    },
    volatility: {
      name: 'Volatility against its region',
      sentence: (f: CheckFacts) =>
        f.level === 'Ok'
          ? `Its price moves ${f.num(f.n.ratio)}× as much as the typical stock of ${f.s.region} (${f.n.peers} stocks), at most ${f.num(f.n.warn, 0)}×.`
          : `Its price moves ${f.num(f.n.ratio)}× as much as the typical stock of ${f.s.region} (${f.n.peers} stocks); ${f.level === 'Warn' ? `warning above ${f.num(f.n.warn, 0)}×` : `alert above ${f.num(f.n.alert)}×`}.`,
      why: 'Volatility measures how widely the daily price moves up and down, expressed over a year. Compared with the median of its region it shows whether this stock swings more than a typical one.'
    },
    'rise-12m': {
      name: 'Rise over 12 months',
      sentence: (f: CheckFacts) =>
        f.level === 'Ok'
          ? `Over the last 12 months its price changed ${f.signed(f.n.move)}, less than the ${f.pct(f.n.warn, 0)} rise that would call for a second look.`
          : `It rose ${f.pct(f.n.move, 0)} in a year: check you are not choosing it only for the rise.`,
      why: 'A large rise in twelve months can mean the price has run ahead of the company’s results, and choosing a stock only for its rise is a common mistake. It is a reminder to check why the stock is of interest, not a prediction.'
    },
    'fall-12m': {
      name: 'Fall over 12 months',
      sentence: (f: CheckFacts) =>
        f.level === 'Ok'
          ? `Over the last 12 months its price changed ${f.signed(f.n.move)}, without a fall of ${f.pct(f.n.warn, 0)} or more.`
          : `It fell ${f.pct(Math.abs(f.n.move), 0)} in a year: check why it fell.`,
      why: 'A large fall in twelve months can reflect a real problem or an overreaction, and the price alone does not say which. It is a reminder to find out why it fell.'
    },
    'report-age': {
      name: 'Age of the latest annual report',
      sentence: (f: CheckFacts) => {
        const age = `${f.num(f.n.months)} months`;
        const from =
          f.s.basis === 'filed' ? `filed on ${f.date(f.s.date)}` : `fiscal year ended ${f.date(f.s.date)}, approximate`;
        return f.level === 'Ok'
          ? `The latest annual report (fiscal year ${f.n.fiscalYear}) is ${age} old (${from}).`
          : `The latest annual report (fiscal year ${f.n.fiscalYear}) is ${age} old (${from}; ${f.level === 'Warn' ? `warning from ${f.n.warn}` : `alert after ${f.n.alert}`} months).`;
      },
      why: 'Accounts describe the past: the older the latest annual report, the more the company may have changed since. Official reports are dated by their filing day; Yahoo’s are dated by the year-end, so the age is approximate.'
    },
    'price-age': {
      name: 'Age of the price',
      sentence: (f: CheckFacts) => {
        if (f.reason === 'no-price') return 'There is no price.';
        if (f.level === 'Ok') return `The price is from ${f.date(f.s.date)}: the latest session or the one before.`;
        return f.level === 'Warn'
          ? `The price is ${f.n.days} days old (${f.date(f.s.date)}).`
          : `The price is ${f.n.days} days old (${f.date(f.s.date)}; alert after ${f.n.alert}).`;
      },
      why: 'A stale price means that the figures built on it (valuation, return, moves) describe a market that has since changed. A price from the latest session or the one before is current enough for this purpose.'
    },
    'pe-band': {
      name: 'Price-to-earnings in its usual band',
      sentence: (f: CheckFacts) => {
        const pe = f.num(f.n.pe);
        if (f.level === 'Ok')
          return `The price-to-earnings ratio is ${pe} (${f.s.year}), within the usual band of ${f.num(f.n.low, 0)} to ${f.num(f.n.high, 0)}.`;
        if (f.n.pe < f.n.low)
          return `The price-to-earnings ratio is ${pe} (${f.s.year}), below ${f.num(f.n.low, 0)}: a very low ratio often means the market expects earnings to fall.`;
        if (f.level === 'Warn')
          return `The price-to-earnings ratio is ${pe} (${f.s.year}), above ${f.num(f.n.high, 0)}: the price already counts on growth that has not happened yet.`;
        return `The price-to-earnings ratio is ${pe} (${f.s.year}), above ${f.num(f.n.alert, 0)}.`;
      },
      why: 'The price-to-earnings ratio (P/E) is the price divided by the earnings per share of a year. A very high P/E asks the buyer to pay for growth that has not happened yet, while a very low one often means the market expects earnings to fall.'
    },
    peg: {
      name: 'PEG, with past growth',
      sentence: (f: CheckFacts) =>
        `The PEG is ${f.num(f.n.peg, 2)}: a price-to-earnings ratio of ${f.num(f.n.pe)} over earnings growth of ${f.pct(f.n.growth)} a year (${f.n.years} years, ${f.s.firstYear}–${f.s.lastYear}). The growth is the past one, not a forecast.`,
      why: 'The PEG relates the P/E to the yearly growth of earnings per share. Here the growth is the past one, not a forecast, so it is only a reference: a PEG near or below 1 is usually read as a price in line with the growth.'
    },
    'p-fcf': {
      name: 'Price over free cash flow',
      sentence: (f: CheckFacts) =>
        `The price is ${f.num(f.n.ratio)} times the free cash flow per share of ${f.s.year}: a free cash flow yield of ${f.pct(f.n.yield)}.`,
      why: 'Price over free cash flow shows how many euros are paid for each euro of cash the company generates in a year, and its inverse is the free cash flow yield. It is less affected by accounting choices than the P/E.'
    },
    roic: {
      name: 'Return on invested capital (ROIC)',
      sentence: (f: CheckFacts) => {
        const value = f.pct(f.n.value);
        const tax =
          f.s.taxBasis === 'notional'
            ? ` The tax rate (${f.pct(f.n.taxRate, 0)}) is an assumption, not the company’s own.`
            : ` Tax rate: ${f.pct(f.n.taxRate)}, the company’s own.`;
        const very = f.notes.includes('very-high')
          ? ` That is very high (above ${f.pct(f.n.veryHigh, 0)}), worth checking that it lasts.`
          : '';
        if (f.level === 'Ok')
          return `The return on invested capital was ${value} in ${f.s.year}, at least ${f.pct(f.n.ok, 0)}.${very}${tax}`;
        if (f.level === 'Warn')
          return `The return on invested capital was ${value} in ${f.s.year}, between ${f.pct(f.n.warn, 0)} and ${f.pct(f.n.ok, 0)}.${tax}`;
        return `The return on invested capital was ${value} in ${f.s.year}, below ${f.pct(f.n.warn, 0)}.${tax}`;
      },
      why: 'Return on invested capital (ROIC) is the operating profit after tax divided by the money invested in the business, which is equity plus net debt. A return well above the cost of that capital means each euro invested creates value, and it is what lets a company grow by reinvesting.'
    },
    'roic-years': {
      name: 'Years with a good ROIC',
      sentence: (f: CheckFacts) => {
        const assumed = f.notes.includes('notional-tax') ? ' (tax rate assumed in some years)' : '';
        return f.level === 'Ok'
          ? `${f.n.good} of the last ${f.n.known} years had a return on invested capital of ${f.pct(f.n.threshold, 0)} or more${assumed}.`
          : `Only ${f.n.good} of the last ${f.n.known} years had a return on invested capital of ${f.pct(f.n.threshold, 0)} or more${assumed}.`;
      },
      why: 'This line counts how many of the last years the return on invested capital was at least 12 %. A high return in one year can be luck, while a high return year after year points to a lasting advantage.'
    },
    roe: {
      name: 'Return on equity (ROE)',
      sentence: (f: CheckFacts) => {
        const value = f.pct(f.n.value);
        const debt = f.notes.includes('leverage-inflated')
          ? ' It rests on heavy debt, which can inflate the figure.'
          : '';
        if (f.level === 'Ok')
          return `The return on equity was ${value} in ${f.s.year}, at least ${f.pct(f.n.ok, 0)}.${debt}`;
        if (f.level === 'Warn')
          return `The return on equity was ${value} in ${f.s.year}, between ${f.pct(f.n.warn, 0)} and ${f.pct(f.n.ok, 0)}.${debt}`;
        return `The return on equity was ${value} in ${f.s.year}, below ${f.pct(f.n.warn, 0)}.${debt}`;
      },
      why: 'Return on equity (ROE) is net profit divided by the shareholders’ equity. A very high figure can come from heavy debt rather than from a good business, so it is read together with the debt lines.'
    },
    'net-margin': {
      name: 'Net margin',
      sentence: (f: CheckFacts) => {
        const value = f.pct(f.n.value);
        if (f.level === 'Ok') return `The net margin was ${value} in ${f.s.year}, at least ${f.pct(f.n.ok, 0)}.`;
        if (f.level === 'Warn') return `The net margin was ${value} in ${f.s.year}, below ${f.pct(f.n.ok, 0)}.`;
        return `The company made a loss in ${f.s.year}: a net margin of ${value}.`;
      },
      why: 'The net margin is net profit divided by revenue: how much of each euro sold is left for shareholders. It is compared with competitors in the same sector, because normal margins differ widely between a supermarket and a software company.'
    },
    'revenue-cagr': {
      name: 'Revenue growth',
      sentence: (f: CheckFacts) => {
        const span = `${f.n.years} years, ${f.s.firstYear}–${f.s.lastYear}`;
        if (f.reason === 'latest-not-positive')
          return `Revenue is not positive in ${f.s.lastYear}, so its growth cannot be measured (${span}).`;
        if (f.level === 'Ok')
          return `Revenue grew ${f.pct(f.n.rate)} a year (${span}), at least ${f.pct(f.n.good, 0)}.`;
        if (f.level === 'Warn') return `Revenue grew ${f.pct(f.n.rate)} a year (${span}), below ${f.pct(f.n.good, 0)}.`;
        return `Revenue fell ${f.pct(Math.abs(f.n.rate))} a year (${span}).`;
      },
      why: 'Revenue growth is the compound yearly rate (CAGR) at which sales grew over the last years. A business that sells more every year has room to earn more, while shrinking sales make growing profit harder.'
    },
    'eps-cagr': {
      name: 'Earnings per share growth',
      sentence: (f: CheckFacts) => {
        const span = `${f.n.years} years, ${f.s.firstYear}–${f.s.lastYear}`;
        if (f.reason === 'latest-not-positive')
          return `Earnings per share are not positive in ${f.s.lastYear}, after being positive in ${f.s.firstYear} (${span}).`;
        if (f.level === 'Ok')
          return `Earnings per share grew ${f.pct(f.n.rate)} a year (${span}), at least ${f.pct(f.n.good, 0)}.`;
        if (f.level === 'Warn')
          return `Earnings per share grew ${f.pct(f.n.rate)} a year (${span}), below ${f.pct(f.n.good, 0)}.`;
        return `Earnings per share fell ${f.pct(Math.abs(f.n.rate))} a year (${span}).`;
      },
      why: 'Earnings per share growth is the compound yearly rate at which the profit that belongs to each share has grown. It is the growth that reaches the shareholder, after the effect of new shares or share repurchases.'
    },
    'fcf-per-share-cagr': {
      name: 'Free cash flow per share growth',
      sentence: (f: CheckFacts) => {
        const span = `${f.n.years} years, ${f.s.firstYear}–${f.s.lastYear}`;
        if (f.reason === 'latest-not-positive')
          return `Free cash flow per share is not positive in ${f.s.lastYear}, after being positive in ${f.s.firstYear} (${span}).`;
        if (f.level === 'Ok') return `Free cash flow per share grew ${f.pct(f.n.rate)} a year (${span}).`;
        return `Free cash flow per share did not grow: ${f.signed(f.n.rate)} a year (${span}).`;
      },
      why: 'Free cash flow per share is the cash left after investing in the business, divided by the number of shares. Its growth shows whether the cash the company generates grows faster than its share count.'
    },
    'sales-vs-profit': {
      name: 'Sales against profit',
      sentence: (f: CheckFacts) => {
        if (f.reason === 'profit-not-positive')
          return `Revenue grew ${f.pct(f.n.revenueRate)} a year over ${f.n.years} years, yet net profit is not positive at the end of it.`;
        if (f.level === 'Warn')
          return `Revenue grew ${f.pct(f.n.revenueRate)} a year while net profit fell ${f.pct(Math.abs(f.n.profitRate ?? 0))} a year, over ${f.n.years} years.`;
        return `Sales and net profit do not move in opposite directions over ${f.n.years} years: revenue ${f.signed(f.n.revenueRate)} a year, net profit ${f.signed(f.n.profitRate ?? 0)} a year.`;
      },
      why: 'This line compares the growth of sales with the growth of net profit over the same years. A company that sells more each year while earning less deserves a closer look at its costs and prices.'
    },
    'interest-coverage': {
      name: 'Interest coverage',
      sentence: (f: CheckFacts) => {
        if (f.reason === 'no-interest-cost') return `It paid no interest in ${f.s.year}.`;
        const times = f.num(f.n.ratio);
        if (f.level === 'Ok')
          return `Operating profit covers the interest ${times} times (${f.s.year}), at least ${f.num(f.n.ok, 0)}.`;
        if (f.level === 'Warn')
          return `Operating profit covers the interest ${times} times (${f.s.year}), below ${f.num(f.n.ok, 0)}.`;
        return `Operating profit covers the interest only ${times} times (${f.s.year}), below ${f.num(f.n.alert, 0)}.`;
      },
      why: 'Interest coverage is operating profit divided by the interest paid on debt. The lower it is, the less room there is to pay interest if profits fall.'
    },
    origin: {
      name: 'Origin of the data',
      sentence: () => '',
      why: 'Where a figure comes from and how it was built changes how far it can be trusted: a personal-use source is not an official filing, and derived or inferred figures are estimates made from others. A draft sector map may place a company among the wrong peers.'
    }
  }
};
