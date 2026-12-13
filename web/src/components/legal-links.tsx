import { Link } from 'react-router';
import { useT } from '@/lib/i18n/use-t';

/** Links to the two legal pages, which anyone can read without signing in. */
export function LegalLinks({ className }: { className?: string }) {
  const t = useT();
  return (
    <nav aria-label={t.common.legal} className={className}>
      <Link to="/privacy" className="underline underline-offset-4 hover:text-foreground">
        {t.common.privacy}
      </Link>
      <span aria-hidden="true"> · </span>
      <Link to="/terms" className="underline underline-offset-4 hover:text-foreground">
        {t.common.terms}
      </Link>
    </nav>
  );
}
