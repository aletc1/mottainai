import { Link } from 'react-router';
import { useT } from '@/lib/i18n/use-t';

export function NotFoundPage() {
  const t = useT();
  return (
    <div className="space-y-2">
      <h1 className="text-2xl font-semibold">{t.notFound.title}</h1>
      <p className="text-muted-foreground">
        <Link to="/" className="underline underline-offset-4">
          {t.notFound.back}
        </Link>
      </p>
    </div>
  );
}
