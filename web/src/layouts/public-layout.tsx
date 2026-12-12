import { Outlet } from 'react-router';
import { LegalLinks } from '@/components/legal-links';

/** The frame of the pages you can see without signing in: the login page and the invitation page. */
export function PublicLayout() {
  return (
    <div className="flex min-h-svh flex-col items-center justify-center bg-background px-4 py-10 text-foreground">
      <div className="w-full max-w-sm space-y-6">
        <p className="text-center text-2xl font-semibold tracking-tight">Mottainai</p>
        <Outlet />
        <LegalLinks className="text-center text-xs text-muted-foreground" />
      </div>
    </div>
  );
}
