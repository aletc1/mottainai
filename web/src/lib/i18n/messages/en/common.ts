export const common = {
  close: 'Close',
  copy: 'Copy',
  copied: 'Copied',
  language: 'Language / Idioma',
  invitationLink: 'Invitation link',
  invitationLinkNotice: 'Send this link to the person you are inviting. It is shown only now.',
  singleUseUntil: (date: string) => `Single use. Valid until ${date}.`,
  serverUnreachableTitle: 'Cannot reach the server',
  serverUnreachableBody: 'Check your connection and reload the page.',
  legal: 'Legal',
  privacy: 'Privacy',
  terms: 'Terms',
  ago: {
    never: 'never',
    justNow: 'just now',
    minutes: (n: number) => `${n} min ago`,
    hours: (n: number) => `${n} h ago`,
    days: (n: number) => `${n} d ago`
  }
};
