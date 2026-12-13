import { Link, Outlet } from 'react-router';
import { LanguageSwitcher } from '@/components/language-switcher';
import { LegalLinks } from '@/components/legal-links';
import { useT } from '@/lib/i18n/use-t';

/** The frame of the legal pages: wider than the sign-in frame, and the same whether or not you are signed in. */
export function LegalLayout() {
  const t = useT();
  return (
    <div className="flex min-h-svh flex-col bg-background text-foreground">
      <header className="border-b px-4 py-3">
        <div className="mx-auto flex w-full max-w-2xl items-center justify-between">
          <div className="flex items-center gap-1">
            <LanguageSwitcher />
            <Link to="/" className="text-xl font-semibold tracking-tight">
              {t.nav.brand}
            </Link>
          </div>
          <LegalLinks className="text-sm text-muted-foreground" />
        </div>
      </header>
      <main className="mx-auto w-full max-w-2xl flex-1 px-4 py-8">
        <Outlet />
      </main>
    </div>
  );
}
