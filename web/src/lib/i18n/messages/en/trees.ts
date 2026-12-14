export const trees = {
  categories: {
    title: 'Categories',
    intro:
      'Every movement has one category, so totals never count it twice. A category can have as many levels below it as you need.',
    newItem: 'New category',
    newBelow: (name: string) => `New category below ${name}`,
    mergeNote:
      'Its movements, children and rules move to the category you choose, and this one is archived. A merge cannot be undone as a whole.'
  },
  tags: {
    title: 'Tags',
    intro:
      'A movement can carry any number of tags, across categories (for example "Tax-deductible" or "Holidays 2026").',
    newItem: 'New tag',
    newBelow: (name: string) => `New tag below ${name}`,
    mergeNote:
      'Its movements, children and rules move to the tag you choose, and this one is archived. A merge cannot be undone as a whole.'
  },
  list: {
    showArchived: 'Show archived',
    expand: 'Expand',
    collapse: 'Collapse',
    inherited: ' (inherited)',
    builtIn: 'Built in',
    totalHint: 'Booked movements directly in it, not in what is below it. Pending ones are not counted.',
    movementCount: (n: number) => (n === 1 ? '1 movement' : `${n} movements`),
    addBelow: 'Add below',
    rename: 'Rename',
    style: 'Style',
    moveTo: 'Move to…',
    mergeInto: 'Merge into…',
    archive: 'Archive',
    restore: 'Restore'
  },
  nature: {
    Fixed: 'Fixed',
    Essential: 'Essential',
    Discretionary: 'Discretionary',
    Variable: 'Variable (follows income)'
  } as Record<string, string>,
  dialog: {
    rename: (name: string) => `Rename ${name}`,
    move: (name: string) => `Move ${name} to…`,
    merge: (name: string) => `Merge ${name} into…`,
    style: (name: string) => `Style of ${name}`,
    merged: 'Merged',
    mergedBody: 'The movements were moved. This is what changed:',
    name: 'Name',
    nameTip: 'Tip: "Housekeeping/Taxes" creates both levels if they do not exist.',
    newParent: 'New parent',
    topLevel: '(top level)',
    moveNote: 'Everything below it moves along.',
    mergeInto: 'Merge into',
    choose: 'Choose…',
    avoidable: 'How avoidable is it?',
    sameAsParent: 'Same as the parent',
    colour: 'Colour',
    noColour: 'No colour',
    save: 'Save',
    mergeAction: 'Merge',
    cancel: 'Cancel'
  },
  node: {
    nodeFallback: 'Node',
    thisNode: 'This node',
    evolution: 'Evolution',
    granularity: 'Granularity',
    byMonth: 'By month',
    byYear: 'By year',
    currency: 'Currency',
    lastMonths: (n: number) => `Last ${n} months`,
    noMovements: 'There are no movements for this node yet.',
    noBooked: (withHolder: boolean) => `No booked movements for this node${withHolder ? ' and holder' : ''} yet.`,
    overlapNote: 'A movement can carry several tags, so the parts can add up to more than the total.',
    chartTitle: (name: string, yearly: boolean) => `${name} by ${yearly ? 'year' : 'month'}`,
    summary: (name: string, income: boolean, amount: string, period: string, change: string | null, yearly: boolean) =>
      `${name} ${income ? 'income' : 'spending'}: ${amount} in ${period}${
        change ? `, ${change} on the ${yearly ? 'year' : 'same month'} before` : ''
      }.`,
    tableCaption: (path: string, yearly: boolean, currency: string) =>
      `${path} by ${yearly ? 'year' : 'month'}, in ${currency}`,
    colYear: 'Year',
    colMonth: 'Month',
    colTotal: 'Total',
    colVsYear: 'vs previous year',
    colVsMonth: 'vs a year earlier',
    onThisNode: 'On this node',
    uncategorised: 'Uncategorised',
    colMovements: 'Movements',
    see: 'See',
    partialTitle: 'Partial: the history does not cover the whole period yet',
    footnote: (income: boolean) =>
      `* Partial: the history does not cover the whole period (or it is still running), so it is not compared. Amounts are ${income ? 'income' : 'money out'}, shown positive.`,
    totalForPeriod: 'Total for the period',
    totalFor: (label: string) => `Total for ${label}`,
    pendingNotCounted: 'Pending, not counted above:',
    overlapCount: (n: number) =>
      `${n} ${n === 1 ? 'movement carries' : 'movements carry'} more than one of these tags, so the parts add up to more than the total.`,
    breakdownCaption: 'Breakdown of the total by child',
    directlyOnThis: 'Directly on this node',
    openInExplorer: 'Open in the explorer'
  },
  chart: {
    partialSuffix: ' (partial)',
    total: 'Total',
    directlyOn: (name: string) => `Directly on ${name}`,
    uncategorised: 'Uncategorised',
    partialLegend: '* partial period (faded)'
  }
};
