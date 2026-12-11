import { Link } from 'react-router';

export function NotFoundPage() {
  return (
    <div className="space-y-2">
      <h1 className="text-2xl font-semibold">Page not found</h1>
      <p className="text-muted-foreground">
        <Link to="/" className="underline underline-offset-4">
          Back to the home page
        </Link>
      </p>
    </div>
  );
}
