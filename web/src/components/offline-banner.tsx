import { WifiOff } from 'lucide-react';
import { useOnline } from '@/hooks/use-online';

/** The app shell opens without a connection, but nothing financial is kept on the device, so there is nothing to show until it is back. */
export function OfflineBanner() {
  if (useOnline()) return null;
  return (
    <div role="status" className="flex items-center gap-2 border-b bg-muted px-4 py-2 text-sm">
      <WifiOff className="size-4 shrink-0" aria-hidden="true" />
      <span>
        You are offline. Mottainai keeps no financial data on this device, so figures come back when the connection
        does.
      </span>
    </div>
  );
}
