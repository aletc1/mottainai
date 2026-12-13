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
    title: 'Top spending categories',
    incomeTitle: 'Top income sources',
    noSpending: 'No spending in this period.',
    noIncome: 'No income in this period.',
    shareOfIncome: (share: string) => `${share} of income`,
    uncategorised: 'Uncategorised',
    total: 'in total',
    other: 'Other categories',
    shareOfSpending: (share: string) => `${share} of spending`,
    vsUsual: (amount: string) => `vs usual (${amount})`,
    vsUsualToDate: (amount: string) => `vs usual to date (${amount})`
  },
  cards: {
    title: 'Your cards',
    add: 'Add a card',
    edit: 'Edit',
    editCard: (title: string) => `Edit the card ${title}`,
    moveUp: (title: string) => `Move ${title} up`,
    moveDown: (title: string) => `Move ${title} down`,
    empty:
      'Follow what matters to you: a house, your loans, a subscription. A card adds up the movements of a category and/or a tag, and Claude can set one up for you.',
    noMovements: 'No movements in this period',
    total: 'Total',
    overlap: (n: number) =>
      `${n} ${n === 1 ? 'movement is' : 'movements are'} counted in more than one row, so the rows add up to more than the movements.`,
    sign: { net: 'net', debit: 'money out', credit: 'money in' } as Record<string, string>,
    editor: {
      newTitle: 'New card',
      editTitle: 'Edit card',
      title: 'Title',
      hint: 'Each row adds up the booked movements in a category and/or a tag, with their subcategories. With both, a movement must match both.',
      rows: 'Rows',
      label: 'Label',
      category: 'Category',
      tag: 'Tag',
      anyCategory: 'Any category',
      anyTag: 'Any tag',
      counts: 'Counts',
      net: 'Net (in minus out)',
      debit: 'Money out only',
      credit: 'Money in only',
      addRow: 'Add a row',
      removeRow: (n: number) => `Remove row ${n}`,
      rowUp: (n: number) => `Move row ${n} up`,
      rowDown: (n: number) => `Move row ${n} down`,
      needNode: 'Every row needs a label and a category or a tag.',
      save: 'Save',
      saving: 'Saving…',
      cancel: 'Cancel',
      delete: 'Delete this card',
      confirmDelete: 'Yes, delete it',
      deleteNote: 'Only the card goes; your movements are not touched.'
    }
  },
  biggest: {
    title: 'Biggest movements',
    subtitle:
      'The largest booked movements of the period, in or out. Transfers between your own accounts are left out.',
    none: 'No movements in this period.',
    uncategorised: 'Uncategorised',
    kinds: {
      Expense: 'Expense',
      Income: 'Income',
      Transfer: 'Transfer',
      Saving: 'Savings',
      Refund: 'Refund',
      Uncategorised: 'Uncategorised'
    } as Record<string, string>,
    open: (text: string) => `Open the movement: ${text}`,
    noText: 'No description',
    share: 'Amounts are your share of each movement.'
  },
  moneyFlow: {
    title: 'Where did the money go?',
    income: 'Income',
    spending: 'Spending',
    net: 'Income minus spending',
    netHint: 'before savings, investments and loans',
    ownAccounts: 'Between your own accounts',
    change: 'Change in cash',
    summary: (net: string, change: string) =>
      `Income minus spending was ${net}; after savings, investments, loans and other transfers, cash changed by ${change}.`,
    moneyIn: 'Money in',
    moneyOut: 'Money out',
    subtotal: 'Subtotal or total',
    totalBelowZero: 'Total below zero',
    caption: (currency: string) => `Where the money went, in ${currency}`,
    step: 'Step',
    amount: 'Amount',
    movements: 'Movements',
    ownAccountsNote:
      'Money moved between your own accounts should come to about nothing. What is left went to, or came from, an account that is not connected.'
  },
  natureTitle: 'Fixed, essential, discretionary',
  banks: 'Banks',
  connections: {
    allAccounts: 'All accounts',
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
    vsUsual: (amount: string) => (amount ? `vs usual (${amount})` : 'vs usual'),
    vsUsualToDate: (amount: string) => `vs usual to date (${amount})`,
    vsAveragePoints: 'vs the average (points)',
    noHistory: 'No earlier history to compare with yet',
    partlyCovered: 'Last year is only partly covered by the history',
    partlyCoveredFrom: (start: string) => `Last year is only partly covered: the history starts on ${start}`,
    noMovementsYet: 'no movements yet'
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
