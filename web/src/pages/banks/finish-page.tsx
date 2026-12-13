import { useEffect, useRef, useState } from 'react';
import { Link, useNavigate } from 'react-router';
import { ErrorNotice } from '@/components/error-notice';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { useCompleteBankConnection } from '@/hooks/data/banks';
import { useSession } from '@/hooks/data/session';
import { useT } from '@/lib/i18n/use-t';

const storageKey = 'mottainai.bank-return';

interface BankReturn {
  code: string;
  state: string;
  error: string;
}

/**
 * Where the server sends a bank redirect that arrived without a session (the bank's own app opened another browser). The authorisation code and the state are in
 * the URL fragment, which no server or log ever sees: they are kept in this tab's session storage only until the person has signed in, then posted once and
 * forgotten. The address bar is cleaned straight away.
 */
/** Moves the redirect's fragment into session storage and cleans the address bar. Idempotent, so it is safe to call from a state initialiser. */
function captureReturn(): boolean {
  if (window.location.hash.length > 1) {
    const fragment = new URLSearchParams(window.location.hash.slice(1));
    sessionStorage.setItem(
      storageKey,
      JSON.stringify({
        code: fragment.get('code') ?? '',
        state: fragment.get('state') ?? '',
        error: fragment.get('error') ?? ''
      } satisfies BankReturn)
    );
    window.history.replaceState(null, '', window.location.pathname);
  }
  return sessionStorage.getItem(storageKey) !== null;
}

export function FinishPage() {
  const t = useT().banks.finish;
  const navigate = useNavigate();
  const { data: session, isPending } = useSession();
  const complete = useCompleteBankConnection();
  const started = useRef(false);
  const [pending] = useState(captureReturn);

  useEffect(() => {
    if (isPending || started.current || !pending) return;
    started.current = true;
    if (!session) {
      void navigate('/login?returnUrl=%2Fbanks%2Ffinish', { replace: true });
      return;
    }
    const returned = JSON.parse(sessionStorage.getItem(storageKey) ?? '{}') as BankReturn;
    sessionStorage.removeItem(storageKey);
    if (returned.error) {
      void navigate('/banks?error=bank_error', { replace: true });
      return;
    }
    complete.mutate(
      { code: returned.code, state: returned.state },
      { onSuccess: (done) => void navigate(`/banks/${done.connectionId}`, { replace: true }) }
    );
    // eslint-disable-next-line react-hooks/exhaustive-deps -- runs once, guarded by the ref
  }, [isPending, session, pending]);

  const missing = !pending;

  return (
    <Card>
      <CardHeader>
        <CardTitle>{t.title}</CardTitle>
        <CardDescription>{t.description}</CardDescription>
      </CardHeader>
      <CardContent className="space-y-3">
        {!complete.isError && !missing && <Skeleton className="h-10 w-full" />}
        <ErrorNotice error={complete.error} />
        {missing && <ErrorNotice code="state-invalid" error={new Error('no state')} />}
        {(complete.isError || missing) && (
          <Link to="/banks" className="text-sm underline">
            {t.back}
          </Link>
        )}
      </CardContent>
    </Card>
  );
}
