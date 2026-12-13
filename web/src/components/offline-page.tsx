import { WifiOff } from 'lucide-react';
import { Button } from '@/components/ui/button';

/** What opens when the app is started without a connection: the shell, an explanation and a way to try again. */
export function OfflinePage() {
  return (
    <div className="mx-auto flex min-h-svh max-w-md flex-col items-center justify-center gap-4 px-6 text-center">
      <WifiOff className="size-10 text-muted-foreground" aria-hidden="true" />
      <h1 className="text-2xl font-semibold tracking-tight">You are offline</h1>
      <p className="text-sm text-muted-foreground">
        Mottainai needs a connection to show your finances. Nothing financial is stored on this device, so there is
        nothing to read until you are back online.
      </p>
      <Button onClick={() => window.location.reload()}>Try again</Button>
    </div>
  );
}
