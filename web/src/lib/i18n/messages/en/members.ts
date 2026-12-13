export const members = {
  title: 'Members',
  roles: { Member: 'Member', Owner: 'Owner' },
  list: {
    title: 'Members',
    description: "Everyone here sees all of the family's data. Only Owners manage members and invitations.",
    fallbackName: 'Member',
    you: '(you)',
    meta: (email: string | null, providers: string, since: string) =>
      `${email ?? 'no e-mail'} · ${providers || 'no sign-in method'} · since ${since}`,
    roleOf: (name: string | null) => `Role of ${name ?? 'member'}`,
    confirmRemoval: 'Confirm removal',
    remove: 'Remove'
  },
  form: {
    title: 'Invite someone',
    description:
      'They sign in with Google or Microsoft through a single-use link that is valid for 72 hours. The e-mail is only a reminder of who it is for.',
    email: 'E-mail (optional)',
    emailPlaceholder: 'name@example.com',
    role: 'Role',
    createLink: 'Create link'
  },
  invitations: {
    title: 'Invitations',
    description:
      'The links themselves are not kept anywhere, so they cannot be shown again. Revoke one to make it stop working.',
    dates: (created: string, expires: string) => `Created ${created} · valid until ${expires}`,
    states: { Pending: 'Pending', Accepted: 'Accepted', Revoked: 'Revoked', Expired: 'Expired' },
    revoke: 'Revoke'
  }
};
