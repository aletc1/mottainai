export const explore = {
  title: 'Explore',
  whatToExplore: 'What to explore',
  categories: 'Categories',
  tags: 'Tags',
  direction: 'Direction',
  spending: 'Spending',
  income: 'Income',
  view: 'View',
  bars: 'Bars',
  treemap: 'Treemap',
  currency: 'Currency',
  breadcrumb: 'Breadcrumb',
  allCategories: 'All categories',
  allTags: 'All tags',
  uncategorised: 'Uncategorised',
  directlyOn: (name: string) => `Directly on ${name}`,
  noMovementsInPeriod: 'No movements in this period.',
  nothingInView: 'Nothing in this view for the period.',
  movementCount: (n: number) => (n === 1 ? '1 movement' : `${n} movements`),
  seeEvolution: (name: string) => `See how ${name} evolves over time`,
  seeMovements: 'See the movements',
  internalNote: 'The list also holds internal transfers and savings, which the figures leave out.',
  natureTitle: 'Fixed, essential, discretionary and variable',
  onlyNature: (label: string) => `Only the spending marked: ${label}`,
  clearNature: 'Show all spending',
  natureHint: 'Tick a part to see only the categories that feed it, and how it is spread over them.',
  ofParent: (name: string) => `of ${name}`,
  ofWhole: (share: string) => `${share} of all`,
  shareOfAll: (share: string, total: string, direction: 'spend' | 'income') =>
    `${share} of all ${direction === 'spend' ? 'spending' : 'income'} (${total})`,
  natureShare: (share: string, total: string) => `${share} of all spending (${total})`,
  refundNote: 'refund: reduces spending',
  savingsNote: (amount: string) => `${amount} moved to savings and investments (not counted as spending).`,
  pendingNote: (count: number, amount: string) =>
    `${count} pending ${count === 1 ? 'movement' : 'movements'} · ${amount} not counted yet.`,
  holderNote: "A person's totals are their share of each account; joint accounts are listed in full in the movements.",
  tagView: {
    overlapAlert: 'A movement can carry several tags, so tag totals can overlap: do not add them up.',
    overlapCount: (n: number) =>
      `${n} ${n === 1 ? 'movement carries' : 'movements carry'} more than one of these tags, so the parts add up to more than the total.`,
    netTotal: 'Net total (money in minus money out)',
    moneyOut: 'money out',
    moneyIn: 'money in',
    noTagged: 'No tagged movements in this period.'
  },
  leaf: {
    movements: 'Movements',
    seeAll: (n: number) => `See all ${n} movements`,
    openInList: 'Open in the transactions list'
  },
  treemapFigure: {
    biggest: (name: string, share: string, total: string) => `${name} is the biggest part, ${share} of ${total}.`,
    nothing: 'Nothing to show for this level.',
    caption: (title: string, currency: string) => `${title}, in ${currency}`,
    category: 'Category',
    tag: 'Tag',
    amount: 'Amount',
    share: 'Share',
    ofTotal: 'Of total'
  },
  chips: {
    category: (path: string) => `Category: ${path} (and its subcategories)`,
    uncategorised: 'Uncategorised',
    tag: (path: string) => `Tag: ${path} (and its subtags)`,
    joint: 'Joint accounts',
    holder: (who: string) => `Holder: ${who}`,
    me: 'Me',
    aMember: 'a member',
    period: (from: string, to: string) => `Period: ${from} – ${to}`,
    status: (status: string) => `Status: ${status}`,
    statuses: { Booked: 'Booked', Pending: 'Pending', Superseded: 'Replaced', Cancelled: 'Cancelled' } as Record<
      string,
      string
    >,
    moneyOut: 'Money out',
    moneyIn: 'Money in',
    nature: (label: string) => `Spending: ${label}`,
    text: (q: string) => `Text: “${q}”`
  }
};
