import type { CheckFacts } from '@/pages/market/checks/check-facts';

type Counts = { met: number; notMet: number; noData: number; notApplicable: number };

const span = (f: CheckFacts) => `${f.s.firstYear}–${f.s.lastYear}`;
const bound = (f: CheckFacts) => (f.level === 'Ok' ? 'at least' : 'below');

/**
 * The long-term checklist (INV-7b): the initial screen of nine criteria and the thirteen questions of the method, each tied to the checks that answer it and, for the ones only a person or Claude can answer, to who answers. It counts, it never grades:
 * a criterion that is not met is a fact about the company, not an alert, and what is missing is never counted as met.
 */
export const checklist = {
  tab: 'Long-term checklist',
  byQuestion: 'By question',
  tabsLabel: 'How to read the checks',
  intro:
    'A method for studying a company you may own for years: first a demanding screen to decide what is worth studying, then thirteen questions. The app answers the ones that are figures; the others are for you, or for Claude. Nothing here says what to do.',
  key: {
    title: 'Five key indicators',
    names: {
      roic: 'ROIC',
      eps: 'Earnings per share growth',
      fcf: 'Free cash flow per share growth',
      debt: 'Net debt / EBITDA',
      price: 'Price paid'
    },
    noData: 'No data',
    notApplicable: 'Does not apply',
    notPositive: 'not positive',
    perYear: (value: string) => `${value} a year`,
    netCash: 'net cash',
    ebitdaNotPositive: 'EBITDA not positive',
    taxAssumed: 'tax assumed',
    pe: (value: string) => `P/E ${value}`,
    pFcf: (value: string) => `P/FCF ${value}`
  },
  screen: {
    title: 'Initial screen',
    intro:
      'Nine demanding criteria to narrow down the companies worth studying. Many good companies fail it, and a criterion that is not met is not an alert.',
    summary: (c: Counts) =>
      [
        `Meets ${c.met} of ${c.met + c.notMet + c.noData + c.notApplicable}`,
        ...(c.notMet > 0 ? [`${c.notMet} not met`] : []),
        ...(c.noData > 0 ? [`${c.noData} without data`] : []),
        ...(c.notApplicable > 0 ? [`${c.notApplicable} ${c.notApplicable === 1 ? 'does' : 'do'} not apply`] : [])
      ].join(' · '),
    none: 'The initial screen has not been computed for this stock yet.',
    computed: (when: string) => `computed ${when}`,
    outcomes: { Met: 'Met', NotMet: 'Not met', NoData: 'No data', NotApplicable: 'Does not apply' },
    criteria: {
      'market-cap': {
        name: 'Market capitalisation',
        sentence: (f: CheckFacts) =>
          `Market capitalisation: ${f.num(f.n.value / 1e6, 0)} million US dollars, ${bound(f)} ${f.num(f.n.threshold / 1e6, 0)} million.`
      },
      'revenue-cagr': {
        name: 'Revenue growth',
        sentence: (f: CheckFacts) =>
          f.n.value === undefined
            ? 'Revenue was not positive at the end of the period, so its growth cannot reach the line.'
            : `Revenue grew ${f.pct(f.n.value)} a year (${span(f)}), ${bound(f)} ${f.pct(f.n.threshold, 0)}.`
      },
      'eps-cagr': {
        name: 'Earnings per share growth',
        sentence: (f: CheckFacts) =>
          f.n.value === undefined
            ? 'Earnings per share were not positive at the end of the period, so their growth cannot reach the line.'
            : `Earnings per share grew ${f.pct(f.n.value)} a year (${span(f)}), ${bound(f)} ${f.pct(f.n.threshold, 0)}.`
      },
      roic: {
        name: 'Return on invested capital',
        sentence: (f: CheckFacts) =>
          `The return on invested capital was ${f.pct(f.n.value)} in ${f.s.year}${f.s.taxBasis === 'notional' ? ', with an assumed tax rate' : ''}, ${bound(f)} ${f.pct(f.n.threshold, 0)}.`
      },
      roe: {
        name: 'Return on equity',
        sentence: (f: CheckFacts) =>
          `The return on equity was ${f.pct(f.n.value)} in ${f.s.year}, ${bound(f)} ${f.pct(f.n.threshold, 0)}.`
      },
      'net-margin': {
        name: 'Net margin',
        sentence: (f: CheckFacts) =>
          `The net margin was ${f.pct(f.n.value)} in ${f.s.year}, ${bound(f)} ${f.pct(f.n.threshold, 0)}.`
      },
      'net-debt-ebitda': {
        name: 'Net debt over EBITDA',
        sentence: (f: CheckFacts) => {
          if (f.reason === 'net-cash') return 'It has more cash than debt (net cash).';
          if (f.n.value === undefined) return 'It has net debt and an EBITDA that is not positive.';
          return `Net debt is ${f.num(f.n.value)} times EBITDA, ${f.level === 'Ok' ? 'below' : 'not below'} ${f.num(f.n.threshold, 0)}.`;
        }
      },
      'fcf-positive': {
        name: 'Free cash flow',
        sentence: (f: CheckFacts) =>
          `Free cash flow was ${f.level === 'Ok' ? 'positive' : 'not positive'} in ${f.s.year}.`
      },
      'pe-band': {
        name: 'Price-to-earnings',
        sentence: (f: CheckFacts) =>
          `The price-to-earnings ratio is ${f.num(f.n.value)}, ${f.level === 'Ok' ? 'within' : 'outside'} the band of ${f.num(f.n.low, 0)} to ${f.num(f.n.high, 0)}.`
      }
    }
  },
  items: {
    title: 'The thirteen questions',
    intro: 'Each question lists the checks that answer it, with their marks. A question has no mark of its own.',
    forYou: 'This one is for you to answer: nothing is stored about it.',
    claudeFrom: (date: string) => `Claude’s part comes from the analysis saved on ${date}.`,
    claudeOld: 'That analysis is more than 90 days old: ask Claude to update it.',
    claudePart: 'Claude’s part',
    notAnalysed: 'Not analysed yet.',
    askClaude: 'Not analysed yet. Ask Claude, which can read the report:',
    claudeMarks: {
      evidence: 'Claude finds signs of it',
      concern: 'Claude sees a concern',
      unclear: 'Claude finds it unclear'
    },
    noLines: 'No check answers this question.',
    marks: 'Marks of its checks',
    list: {
      'business-model': {
        title: 'I understand how it makes money.',
        hint: 'A useful test: explain in two sentences what it sells, to whom and why they pay.'
      },
      revenue: { title: 'Its revenue grows steadily.' },
      eps: { title: 'Its earnings per share grow.' },
      fcf: { title: 'It generates free cash flow.' },
      roic: { title: 'It has a good ROIC over several years.' },
      debt: { title: 'Its debt is manageable.' },
      margins: { title: 'It keeps or improves its margins.' },
      moat: { title: 'It has lasting competitive advantages.' },
      runway: { title: 'It has opportunities to keep growing.' },
      capital: { title: 'Its managers use capital well.' },
      valuation: { title: 'Its current valuation is reasonable.' },
      risks: { title: 'I know the risks that could harm the business.' },
      'ten-years': {
        title: 'I would keep it for ten years while the reasons I invested remain.',
        hint: 'Write down why you would own it, so you can check later whether those reasons still stand.'
      }
    }
  },
  notes: [
    'The reference bands are orientative: every sector is different, and they do not fit banks or insurers.',
    'A criterion that is not met is a fact about the company, not an alert. The screen is deliberately demanding and leaves out some good companies.',
    'Even an excellent analysis can be wrong. Diversifying helps reduce that risk, although it never removes it.'
  ]
};
