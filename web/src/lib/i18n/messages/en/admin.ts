export const admin = {
  title: 'Administration',
  tabs: {
    families: 'Families',
    market: 'Market data',
    accounts: 'Company accounts',
    funnel: 'Weekly funnel'
  },
  create: {
    title: 'Create a family',
    description:
      'A family is one tenant: everyone in it sees the same data. Make yourself its Owner, or create it and invite the person who will own it.',
    familyName: 'Family name',
    owner: 'Owner',
    inviteOwner: 'Invite someone as Owner',
    me: 'Me',
    meUnavailable: ' (you already belong to a family)',
    submit: 'Create family',
    wasCreated: 'was created',
    sendLink: '. Send the link below to its future Owner.',
    youAreOwner: ' and you are its Owner.',
    revoke: 'Revoke this invitation'
  },
  families: {
    title: 'Families',
    description: 'Names and counts only.',
    none: 'No families yet.',
    created: (date: string) => `created ${date}`,
    members: (n: number) => (n === 1 ? '1 member' : `${n} members`),
    pending: (n: number) => `${n} pending`
  }
};
