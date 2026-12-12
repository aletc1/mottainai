import { ShieldCheck } from 'lucide-react';
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert';

/**
 * Mottainai signs you in through Google or Microsoft and cannot see, let alone enforce, how strongly you proved who you are there. Consumer accounts give
 * the app no reliable signal, so the honest thing is to recommend it.
 */
export function MfaRecommendation() {
  return (
    <Alert>
      <ShieldCheck />
      <AlertTitle>Turn on 2-step verification or a passkey</AlertTitle>
      <AlertDescription>
        <p>
          Anyone who can sign in to your Google or Microsoft account can open this app, and Mottainai cannot require a
          second step for you. Protect those accounts with 2-step verification or a passkey:{' '}
          <a
            className="underline underline-offset-4"
            href="https://myaccount.google.com/signinoptions/two-step-verification"
            target="_blank"
            rel="noreferrer noopener"
          >
            Google
          </a>
          ,{' '}
          <a
            className="underline underline-offset-4"
            href="https://account.microsoft.com/security"
            target="_blank"
            rel="noreferrer noopener"
          >
            Microsoft
          </a>
          .
        </p>
      </AlertDescription>
    </Alert>
  );
}
