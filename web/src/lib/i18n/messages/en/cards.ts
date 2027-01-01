/** Credit cards imported from the bank's files. */
export const cards = {
  holds: (n: number, from: string, to: string) =>
    `${n === 1 ? '1 movement' : `${n} movements`}, from ${from} to ${to}.`,
  empty: 'No statement imported yet.',
  fromFiles: 'Imported from files',
  open: 'Card',
  billed: 'Card bill, not counted',
  billedTo: (card: string) => `This charge pays the bill of ${card}. It is in no total: the card's movements are.`,
  attention: {
    noDetail: (card: string) => `${card}: the latest bill has no card movements. Upload its statement.`,
    differs: (card: string) => `${card}: the latest bill does not add up with the card movements`,
    action: 'Open the card'
  },
  add: {
    button: 'Add a credit card',
    title: 'Add a credit card',
    description:
      'For a card whose movements you download from your bank as a spreadsheet. Its bill in the account stops counting, and its purchases count instead. A debit card does not need this: its purchases are already in the account.',
    account: 'Account that pays the bill',
    name: 'Card name',
    text: 'Text of the bill in the account',
    textHint: 'A part of the description of the charge, for example MASTERCARD.',
    create: 'Create card'
  },
  import: {
    title: 'Import a statement',
    description: 'Files may overlap: a movement already imported is not added again.',
    file: 'Statement file',
    hint: 'CaixaBank card export (.xls or .xlsx). The file is read and not kept.',
    preview: 'Preview',
    recheck: 'Preview with these dates',
    confirm: 'Import',
    summary: (added: number, present: number, skipped: number) =>
      `${added} new · ${present} already imported · ${skipped} before the start date`,
    saved: (added: number) => (added === 1 ? '1 movement imported.' : `${added} movements imported.`),
    range: (from: string, to: string) => `${from} to ${to}`,
    totals: (purchases: string, refunds: string) => `purchases ${purchases}, refunds ${refunds}`,
    noBill:
      'No charge in the paying account contains the card’s bill text, so these purchases would count on top of the bill. Check the text in the card settings, unless the card has not been billed yet.',
    doesNotFit:
      'None of the bills found in the account adds up with these movements. Check that this file is from this card.',
    purchasesFrom: 'Take purchases from',
    ignoredFrom: 'Stop counting bills from',
    datesHint:
      'Bills charged from the second date on stop counting. Purchases before the first date are not imported, because the bill that paid them still counts.'
  },
  charges: {
    title: 'Bills not counted',
    description: 'Each charge in the account and the card movements that explain it.',
    none: 'No bill has stopped counting yet.',
    date: 'Charged on',
    charged: 'Bill',
    purchases: 'Card movements',
    result: 'Check',
    matched: 'Adds up',
    noDetail: 'No movements uploaded',
    differs: (difference: string) => `Differs by ${difference}`
  },
  settings: {
    title: 'Card settings',
    save: 'Save',
    delete: 'Delete card',
    deleteConfirm: 'Delete the card and its movements',
    deleteNote: 'Its movements are removed and its bills count again.'
  }
};
