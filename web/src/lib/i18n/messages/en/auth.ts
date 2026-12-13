export const auth = {
  roles: { Member: 'Member', Owner: 'Owner' },
  continueWith: (provider: string) => `Continue with ${provider}`,
  signingInUnavailable: 'Signing in is not available right now.',
  login: {
    title: 'Sign in',
    description: 'Use the account you were invited with. There is no password to remember.',
    invitationOnly: 'Access is by invitation only. If you have none, ask the person who runs your family.'
  },
  invite: {
    title: 'You are invited',
    description: 'Choose the account you want to use. You can add the other one later from your account page.',
    joiningBefore: 'You are joining ',
    joiningAs: ' as ',
    validUntil: (date: string) => `. The invitation is valid until ${date}.`,
    reopen: 'If you take longer than about 15 minutes, open the link again.'
  },
  mfa: {
    title: 'Turn on 2-step verification or a passkey',
    body: 'Anyone who can sign in to your Google or Microsoft account can open this app, and Mottainai cannot require a second step for you. Protect those accounts with 2-step verification or a passkey: '
  }
};
