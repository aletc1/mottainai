export const dashboard = {
  showChart: 'Show chart',
  showTable: 'Show table',
  change: {
    noData: (label: string) => `No data ${label}`,
    up: 'Up',
    down: 'Down',
    unchanged: 'Unchanged'
  },
  nature: {
    fixed: 'Fixed',
    essential: 'Essential',
    discretionary: 'Discretionary',
    variable: 'Variable (follows income)',
    unassigned: 'No nature set',
    explore: (label: string) => `Explore ${label}`,
    movements: 'Movements',
    movementsOf: (label: string) => `See the movements of ${label}`,
    total: 'of spending',
    noSpending: 'No spending in this period.'
  },
  holder: {
    whose: 'Whose money',
    everyone: 'Everyone',
    me: 'Me',
    member: 'Member',
    joint: 'Joint accounts'
  },
  period: {
    group: 'Period',
    type: 'Period type',
    kinds: { month: 'Month', quarter: 'Quarter', year: 'Year', custom: 'Custom' },
    from: 'From',
    to: 'To',
    previous: 'Previous period',
    next: 'Next period',
    quarterLabel: (quarter: number, year: number) => `Q${quarter} ${year}`
  },
  search: {
    label: 'Find a category or tag',
    placeholder: 'Find a category or tag…',
    matches: 'Matches',
    nothing: 'Nothing matches.',
    category: 'Category',
    tag: 'Tag'
  }
};
