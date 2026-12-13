import { ShieldCheck } from 'lucide-react';
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert';
import { useT } from '@/lib/i18n/use-t';

/**
 * Mottainai signs you in through Google or Microsoft and cannot see, let alone enforce, how strongly you proved who you are there. Consumer accounts give
 * the app no reliable signal, so the honest thing is to recommend it.
 */
export function MfaRecommendation() {
  const t = useT();
  return (
    <Alert>
      <ShieldCheck />
      <AlertTitle>{t.auth.mfa.title}</AlertTitle>
      <AlertDescription>
        <p>
          {t.auth.mfa.body}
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
