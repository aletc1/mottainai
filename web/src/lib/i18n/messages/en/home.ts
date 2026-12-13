export const home = {
  welcome: 'Welcome',
  loadingSummary: 'Loading the summary',
  titleThisMonth: 'How are we doing this month?',
  titleOther: (label: string) => `How did we do · ${label}`,
  dayOf: (day: number, days: number) => ` · day ${day} of ${days}`,
  noFamily: {
    title: 'No family yet',
    link: 'Create a family in Administration',
    after: ', as its Owner or by inviting someone.'
  },
  noMovements: {
    title: 'No movements in this period',
    tryAnother: (start: string) => `Try another period. The history starts on ${start}.`,
    connect: 'Connect a bank and the first import will fill this in.',
    banks: 'Banks'
  },
  figuresIn: (currency: string) => `Figures in ${currency}`,
  pendingSummary: (n: number, amount: string) =>
    `${n} pending ${n === 1 ? 'movement' : 'movements'} · ${amount} not counted yet`,
  seeThem: 'See them',
  uncategorisedShare: (share: string) => `${share} of the spending has no category yet`,
  classifyIt: 'Classify it',
  topCategories: {
    title: 'Top categories',
    noSpending: 'No spending in this period.',
    uncategorised: 'Uncategorised',
    total: 'Total',
    other: 'Other categories',
    ofUsual: (amount: string) => `of what is usual (${amount})`,
    vsUsual: 'vs usual'
  },
  natureTitle: 'Fixed, essential, discretionary',
  banks: 'Banks',
  connections: {
    loading: 'Loading…',
    loadError: 'Connections could not be loaded.',
    none: 'No bank connected yet.',
    connectOne: 'Connect one',
    lastSync: (ago: string) => `Last synchronisation ${ago}`,
    active: 'Active'
  },
  kpi: {
    income: 'Income',
    spending: 'Spending',
    netSavings: 'Net savings',
    savingsRate: 'Savings rate',
    vsSameDays: 'vs the same days last year',
    vsSamePeriod: 'vs the same period last year',
    points: (label: string) => `${label} (points)`,
    vsAverageMonths: (months: number) => `vs the ${months}-month average`,
    vsAverage: 'vs the average',
    vsAveragePoints: 'vs the average (points)',
    noHistory: 'No earlier history to compare with yet',
    partlyCovered: 'Last year is only partly covered by the history',
    ofTypical: (typical: string) => `of a typical period (${typical})`,
    progressLabel: (label: string) => `${label}: share of a typical period`
  },
  monthly: {
    title: 'Last 12 months',
    incomeAbove: (months: number, total: number, net: string) =>
      `Income was above spending in ${months} of ${total} months; the net over them is ${net}.`,
    peak: (month: string, amount: string) => `Spending peaked in ${month} at ${amount}.`,
    partial: ' (partial)',
    income: 'Income',
    spending: 'Spending',
    net: 'Net',
    fadedBars: 'Faded marks are partial months',
    netAbove: 'income above spending',
    netBelow: 'spending above income',
    netAboveZero: 'Net above zero: income exceeded spending',
    netBelowZero: 'Net below zero: spending exceeded income',
    incomeAndSpending: 'Income and spending',
    netPanel: 'Net (income minus spending)',
    caption: (currency: string) => `Income, spending and net by month, in ${currency}`,
    month: 'Month'
  }
};
