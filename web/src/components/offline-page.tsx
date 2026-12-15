import { WifiOff } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { useT } from '@/lib/i18n/use-t';
import { loadStoredFocus } from '@/lib/stored-focus';
import { StoredFocusView } from '@/pages/market/focus/stored-focus-view';

/** What opens when the app is started without a connection: the shell, an explanation and a way to try again. */
export function OfflinePage() {
  const t = useT().pwa.offline;
  // The only thing kept on the device is the last public list of "En el foco" (no family data, never the session): when there is one, it is shown under the explanation.
  const hasList = loadStoredFocus() !== null;
  return (
    <div className="mx-auto flex min-h-svh max-w-5xl flex-col items-center justify-center gap-6 px-6 py-10 text-center">
      <div className="flex max-w-md flex-col items-center gap-4">
        <WifiOff className="size-10 text-muted-foreground" aria-hidden="true" />
        <h1 className="text-2xl font-semibold tracking-tight">{t.title}</h1>
        <p className="text-sm text-muted-foreground">{t.body}</p>
        <Button onClick={() => window.location.reload()}>{t.retry}</Button>
      </div>
      {hasList && (
        <div className="w-full">
          <StoredFocusView />
        </div>
      )}
    </div>
  );
}
