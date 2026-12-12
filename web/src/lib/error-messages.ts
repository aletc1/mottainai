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
  forbidden: 'You are not allowed to do that.',
  // Connectors
  'invalid-connector': 'Check the connector name and capacity.',
  'invalid-application-id': 'That does not look like an Enable Banking application id.',
  'invalid-key': 'That file is not a usable private key (PEM, RSA).',
  'key-exists': 'This connector already has a key.',
  'no-key': 'Generate or import the key first.',
  'no-certificate': 'This connector has no certificate to download.',
  'wrong-application-id': 'Enable Banking does not know that application id. Copy it again from the Control Panel.',
  'key-mismatch':
    'The certificate you uploaded to Enable Banking is not the one of this connector. Upload the downloaded file again.',
  'redirect-url-not-registered':
    'The redirect URL is not registered in the Control Panel yet. Add it and validate again.',
  'not-production': 'That application is a sandbox one. Use a production application.',
  'application-id-in-use': 'Another connector already uses that application id.',
  'connector-misconfigured': 'Enable Banking rejected the connector. Check the application in the Control Panel.',
  'key-service-unavailable': 'The key service is not available right now. Try again later.',
  'key-unavailable': 'The connector key could not be used. Try again later.',
  'key-delete-failed': 'The key could not be deleted. Try again later.',
  'bank-provider-unavailable': 'Enable Banking is not answering right now. Try again in a few minutes.',
  'not-connector-owner': 'Only the person who created the connector can do that.',
  'not-allowed': 'You are not allowed to do that.',
  'connector-not-pending': 'This connector is already active. To use another application, create a new connector.',
  'data-choice-required': 'Choose whether to keep or delete the imported data.',
  'connector-not-found': 'That connector does not exist any more.',
  'connector-not-active': 'The connector is not active yet. Finish its setup first.',
  'connector-full':
    'This connector has no free capacity for more accounts. Use another connector or delete a connection.',
  // Banks
  'connection-exists': 'You already connected this bank through that connector. Reconnect it instead.',
  'connection-not-found': 'That connection does not exist any more.',
  'connection-not-usable': 'This connection cannot be used: reconnect it first.',
  'import-in-progress': 'An import is already running for this connection.',
  'unknown-bank': 'That bank is not available through this connector.',
  'invalid-country': 'Choose a country.',
  'not-connection-owner': 'Only the person who connected the bank can reconnect it.',
  'revoke-failed': 'The bank did not confirm the revocation. Try again later.',
  'state-invalid': 'The bank connection expired or was already used. Start again.',
  'wrong-user': 'The bank connection was started by someone else.',
  'bank-error': 'The bank did not authorise the connection. Start again.',
  'no-code': 'The bank did not return an authorisation. Start again.',
  'session-failed': 'The bank session could not be created. Try again.',
  'bank-unavailable': 'The bank is not answering right now. Try again later.',
  'connector-unavailable': 'The connector could not be used. Check it and try again.',
  // Accounts and transactions
  'invalid-account': 'Check the account name and type.',
  'invalid-holders': 'Holders must be family members and their shares must add up to 100 %.',
  'account-not-found': 'That account does not exist.',
  'invalid-month': 'Choose a valid month.',
  'invalid-filter': 'Check the filters.',
  'invalid-status': 'Choose a valid status.'
};

export function describeError(code: string | undefined | null): string {
  return (code && messages[code]) || 'Something went wrong. Try again.';
}
