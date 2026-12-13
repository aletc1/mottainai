export const account = {
  title: 'Account',
  you: 'You',
  noEmail: 'No e-mail',
  platformAdmin: 'Platform administrator',
  roles: { Member: 'Member', Owner: 'Owner' },
  ofFamily: (name: string) => ` of ${name}`,
  signIn: {
    title: 'Sign-in methods',
    description:
      'You can use either of these to sign in. Link the other one as a backup: if you lose access to one, the other still works. A method can be linked only while you are signed in.',
    linked: 'Linked',
    unlink: 'Unlink',
    link: (provider: string) => `Link ${provider}`,
    onlyMethod: 'The only method cannot be unlinked.'
  },
  devices: {
    title: 'Devices',
    description: 'Signs you out everywhere, this device included. Use it if you lost a phone.',
    signOutAll: 'Sign out of all devices'
  }
};
