import { Outlet } from 'react-router';
import { LanguageSwitcher } from '@/components/language-switcher';
import { LegalLinks } from '@/components/legal-links';
import { useT } from '@/lib/i18n/use-t';

/** The frame of the pages you can see without signing in: the login page and the invitation page. */
export function PublicLayout() {
  const t = useT();
  return (
    <div className="flex min-h-svh flex-col items-center justify-center bg-background px-4 py-10 text-foreground">
      <div className="w-full max-w-sm space-y-6">
        <div className="flex items-center justify-center gap-1">
          <LanguageSwitcher />
          <p className="text-2xl font-semibold tracking-tight">{t.nav.brand}</p>
        </div>
        <Outlet />
        <LegalLinks className="text-center text-xs text-muted-foreground" />
      </div>
    </div>
  );
}
