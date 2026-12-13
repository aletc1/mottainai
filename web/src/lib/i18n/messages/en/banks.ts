export const banks = {
  list: {
    title: 'Bank connections',
    connect: 'Connect a bank',
    empty: 'No bank is connected yet.',
    summary: (owner: string | null, mine: boolean, connector: string, accounts: number) =>
      `${owner ?? 'A member'}${mine ? ' (you)' : ''} · via ${connector} · ${accounts} account${accounts === 1 ? '' : 's'}`,
    consentUntil: (date: string) => `consent until ${date}`
  },
  import: {
    importing: 'Importing…',
    failed: 'Last import failed',
    partial: (ago: string) => `Last import ${ago} (some accounts failed)`,
    last: (ago: string) => `Last import ${ago}`,
    never: 'Not imported yet'
  },
  status: {
    active: 'Active',
    expiresIn: (days: number | null) => `Expires in ${days} d`,
    rateLimited: (time: string) => `Rate-limited, retry ${time}`,
    // The other statuses the server computes; an unknown one is shown as the server sent it.
    other: { Expired: 'Expired', Revoked: 'Revoked', Error: 'Error' } as Record<string, string>
  },
  actions: {
    syncNow: 'Sync now',
    importing: 'Importing…',
    reconnect: 'Reconnect',
    revoke: 'Revoke',
    revokeNotice:
      'This ends the consent at the bank. What was imported stays, but nothing new arrives until you connect again.',
    revokeConnection: 'Revoke connection',
    cancel: 'Cancel'
  },
  connection: {
    via: (owner: string | null, connector: string) => `${owner ?? 'A member'} · via ${connector}`,
    accountFallback: 'Account',
    startedAgo: (ago: string) => `started ${ago}`,
    finishedAt: (when: string) => `finished ${when}`,
    runStatus: {
      Queued: 'Queued',
      Running: 'Running',
      Succeeded: 'Succeeded',
      Failed: 'Failed',
      Partial: 'Partial'
    } as Record<string, string>,
    trigger: {
      Callback: 'Callback',
      Scheduled: 'Scheduled',
      Manual: 'Manual',
      Retry: 'Retry'
    } as Record<string, string>,
    kind: {
      Current: 'Current',
      Card: 'Card',
      Savings: 'Savings',
      Other: 'Other'
    } as Record<string, string>,
    columns: {
      account: 'Account',
      status: 'Status',
      new: 'New',
      updated: 'Updated',
      skipped: 'Skipped',
      reconciled: 'Reconciled',
      cancelled: 'Cancelled',
      missing: 'Missing',
      history: 'History'
    },
    accountsTitle: 'Accounts',
    accountsDescription: 'Name them and say who holds each one. An inactive account is not imported or counted.',
    noAccounts: 'The bank has shared no accounts.',
    edit: 'Edit',
    importedThroughBefore: 'This account is already imported through',
    importedThroughLink: (owner: string | null) => `${owner ?? 'another member'}’s connection`,
    importedThroughAfter: ', so it is not imported again and nothing is counted twice.',
    allAccounts: 'All accounts',
    importsTitle: 'Imports',
    importsDescription: 'The first import brings the whole history the bank gives.',
    noImports: 'No import yet.'
  },
  connect: {
    title: 'Connect a bank',
    needConnector: 'You need an active connector of your own before connecting a bank.',
    createConnector: 'Create a connector',
    bankTitle: 'Bank',
    bankDescription:
      'You will sign in at your bank, which asks you to confirm sharing your accounts. We never see your bank password.',
    connector: 'Connector',
    connectorOption: (name: string, free: number) => `${name} — ${free} free`,
    country: 'Country',
    search: 'Search',
    personal: 'Personal',
    business: 'Business',
    noMatch: 'No bank matches.',
    alreadyConnected: (bank: string, connector: string | undefined) =>
      `You already connected ${bank} through ${connector}. Reconnect it instead of creating a second connection.`,
    reconnect: 'Reconnect',
    continueTo: (bank: string) => `Continue to ${bank}`,
    consentNote:
      'Consent is valid for the longest period the bank allows; you will be asked to reconnect before it ends.'
  },
  finish: {
    title: 'Finishing the bank connection',
    description: 'Do not close this page.',
    back: 'Back to bank connections'
  }
};
