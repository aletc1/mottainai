export const accounts = {
  title: 'Accounts',
  noHolderYet: 'No holder yet',
  jointAccounts: 'Joint accounts',
  member: 'Member',
  inactive: 'Inactive',
  noIban: 'no IBAN',
  noBalanceYet: 'No balance yet',
  owed: 'owed',
  lastImport: (ago: string) => `last import ${ago}`,
  monthlySummary: 'Monthly summary',
  edit: 'Edit',
  movements: 'Movements',
  connection: 'Connection',
  kinds: {
    Current: 'Current',
    Card: 'Card',
    Savings: 'Savings',
    Other: 'Other'
  },
  connectionStatus: {
    Active: 'Connected',
    Expiring: 'Access expires soon',
    ExpiringSoon: 'Access expires very soon',
    Expired: 'Access expired',
    Revoked: 'Access revoked',
    Error: 'Sync failing',
    RateLimited: 'Waiting for the bank'
  } as Record<string, string>,
  empty: {
    before: 'There are no accounts yet.',
    connect: 'Connect a bank',
    after: 'to import them.'
  },
  totalBalance: 'Total balance',
  totalIn: (currency: string) => `Total in ${currency}`,
  totalNote: (accounts: number) =>
    `${accounts === 1 ? '1 account' : `${accounts} accounts`} · the banks' own balances, cards that owe lower it`,
  editor: {
    name: 'Name',
    holder: 'Holder',
    choose: 'Choose…',
    me: 'Me',
    member: 'Member',
    joint: 'Joint (50 % each)',
    custom: 'Custom shares (unchanged)',
    type: 'Type',
    active: 'Active (imported and counted)',
    save: 'Save',
    cancel: 'Cancel'
  },
  summary: {
    month: 'Month',
    bookedMovements: 'Booked movements',
    pendingExtra: (n: number) => ` (+${n} pending)`,
    firstLast: 'First – last date',
    net: 'Net',
    credits: 'Credits',
    debits: 'Debits',
    pendingNotInTotals: 'Pending, not in the totals',
    imported: (booked: number, range: { from: string; to: string } | null) =>
      `Imported in total: ${booked === 1 ? '1 booked movement' : `${booked} booked movements`}${
        range ? `, from ${range.from} to ${range.to}` : ''
      }.`
  },
  attention: {
    label: 'Needs attention',
    aBank: 'A bank',
    reconnect: (bank: string) => `${bank} needs to be reconnected`,
    reconnectAction: 'Reconnect',
    expiring: (bank: string, days: number) => `${bank} access expires in ${days === 1 ? '1 day' : `${days} days`}`,
    renewAction: 'Renew access',
    failing: (bank: string, attempts: number | null, code: string | null) =>
      `${bank} has not synchronised for ${
        attempts === null ? 'several attempts' : attempts === 1 ? '1 attempt' : `${attempts} attempts`
      }${code ? ` (${code})` : ''}`,
    failingAction: 'See details',
    review: (n: number) =>
      n === 1 ? '1 movement is no longer reported by the bank' : `${n} movements are no longer reported by the bank`,
    reviewAction: 'Review'
  }
};
