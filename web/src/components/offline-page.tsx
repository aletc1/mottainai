import { WifiOff } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { useT } from '@/lib/i18n/use-t';

/** What opens when the app is started without a connection: the shell, an explanation and a way to try again. */
export function OfflinePage() {
  const t = useT().pwa.offline;
  return (
    <div className="mx-auto flex min-h-svh max-w-md flex-col items-center justify-center gap-4 px-6 text-center">
      <WifiOff className="size-10 text-muted-foreground" aria-hidden="true" />
      <h1 className="text-2xl font-semibold tracking-tight">{t.title}</h1>
      <p className="text-sm text-muted-foreground">{t.body}</p>
      <Button onClick={() => window.location.reload()}>{t.retry}</Button>
    </div>
  );
}
