/** What to tell the person for the technical codes of the API and of the sign-in redirect. Unknown codes get a plain failure message. */
const messages: Record<string, string> = {
  // Sign-in redirect (?error=)
  'not-invited': 'This account has no invitation. Ask the person who runs your family for one.',
  'invitation-invalid':
    'This invitation is not valid any more: it was used, revoked or has expired. Ask for a new one.',
  'invitation-email-mismatch':
    'This invitation was meant for another e-mail address. Sign in with the account it was sent to.',
  'already-registered': 'This account is already registered. Sign in without the invitation link.',
  'identity-in-use': 'This account is already linked to a person.',
  'provider-already-linked': 'You already have an account linked for this provider.',
  'link-session-mismatch': 'Your session changed while linking. Try again.',
  'provider-error': 'Sign-in did not complete. Try again.',
  'provider-unavailable': 'This sign-in method is not available right now.',
  // API
  'last-owner': 'A family needs at least one Owner.',
  'cannot-remove-self': 'You cannot remove yourself.',
  'member-in-use':
    'This person still holds accounts or connectors. Their access was removed where possible, but they cannot be deleted until those are reassigned.',
  'last-provider': 'Keep at least one sign-in method, or you would lock yourself out.',
  'invitation-already-accepted': 'This invitation was already accepted.',
  'admin-already-in-a-family': 'You already belong to a family.',
  'rate-limited': 'Too many attempts. Wait a minute and try again.',
  'invalid-family': 'Check the family name.',
  forbidden: 'You are not allowed to do that.'
};

export function describeError(code: string | undefined | null): string {
  return (code && messages[code]) || 'Something went wrong. Try again.';
}
