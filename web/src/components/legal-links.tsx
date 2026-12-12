import { Link } from 'react-router';

/** Links to the two legal pages, which anyone can read without signing in. */
export function LegalLinks({ className }: { className?: string }) {
  return (
    <nav aria-label="Legal" className={className}>
      <Link to="/privacy" className="underline underline-offset-4 hover:text-foreground">
        Privacy
      </Link>
      <span aria-hidden="true"> · </span>
      <Link to="/terms" className="underline underline-offset-4 hover:text-foreground">
        Terms
      </Link>
    </nav>
  );
}
