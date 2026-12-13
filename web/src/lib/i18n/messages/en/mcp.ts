export const mcp = {
  scopeLabels: {
    'finance.read': 'Reads your family’s finance data',
    'finance.write': 'Changes categories, tags and rules',
    'market.read': 'Reads market information (prices, history, risk, descriptions)',
    'investment.write': 'Saves investment analyses for your family'
  },
  connectedApps: {
    title: 'Connected apps',
    description:
      'Applications you connected to your family’s data. Disconnecting stops one at once; it would have to ask you again to come back.',
    unverified: 'Unverified',
    meta: (host: string | null, connectedAt: string, lastUsedAt: string | null) =>
      `${host ? `${host} · ` : ''}connected ${connectedAt}${lastUsedAt ? ` · last active ${lastUsedAt}` : ''}`,
    disconnect: 'Disconnect'
  },
  consent: {
    scopes: {
      'finance.read': {
        title: 'Read your family’s finance data',
        detail: 'Transactions, accounts, categories, tags, rules and totals.'
      },
      'finance.write': {
        title: 'Change how it is classified',
        detail:
          'Create categories, tags and rules and reclassify movements. Every change is a draft you can review first, and can be undone.'
      },
      'market.read': {
        title: 'Read market information',
        detail:
          'Prices, history, risk figures and descriptions of stocks, funds and other assets, plus the analyses your family saved.'
      },
      'investment.write': {
        title: 'Save investment analyses for your family',
        detail:
          'Claude can save its written analysis of an asset, which both of you then see on the asset page. You can delete it there. Needs market information.'
      }
    },
    connect: (asker: string) => `Connect ${asker}?`,
    actsForBefore: 'It will act for ',
    actsForAfter: ', with your access.',
    unverifiedTitle: 'Unverified application',
    callsItself: (name: string) => `It calls itself “${name}”, but Mottainai cannot check that.`,
    identifiedByBefore: 'It is identified by ',
    identifiedByAfter: '.',
    registeredBefore: 'It registered itself automatically. Only continue if you started this from ',
    registeredAfter: '.',
    sentBackBefore: 'You will be sent back to ',
    sentBackAfter: '.',
    staysConnected:
      'It stays connected until you remove it under Account → Connected apps, or for 14 days without use.',
    cancel: 'Cancel',
    allow: 'Allow'
  }
};
