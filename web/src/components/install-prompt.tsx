import { Download, Share } from 'lucide-react';
import { useState, useSyncExternalStore } from 'react';
import { Button } from '@/components/ui/button';
import { getInstallPrompt, isIos, isStandalone, promptInstall, subscribeInstall } from '@/lib/pwa';

/**
 * Putting the app on the home screen. Android and desktop browsers offer a real install; iPhone and iPad do not, so the steps are written out. Nothing shows
 * once the app is already running installed, or where the browser offers neither.
 */
export function InstallPrompt() {
  const offer = useSyncExternalStore(subscribeInstall, getInstallPrompt, () => null);
  const [done, setDone] = useState(false);
  const ios = isIos(navigator.userAgent, navigator.platform, navigator.maxTouchPoints);

  if (done || isStandalone()) return null;

  if (offer) {
    return (
      <div className="flex flex-wrap items-center justify-between gap-2 rounded-lg border p-3">
        <p className="text-sm">Install Mottainai on this device to open it like any other app.</p>
        <Button
          size="sm"
          onClick={() => void promptInstall().then((outcome) => outcome === 'accepted' && setDone(true))}
        >
          <Download />
          Install
        </Button>
      </div>
    );
  }

  if (ios) {
    return (
      <div className="space-y-1 rounded-lg border p-3 text-sm">
        <p className="font-medium">Add Mottainai to your Home Screen</p>
        <p className="text-muted-foreground">
          In Safari, tap <Share className="inline size-4 align-text-bottom" aria-label="Share" /> Share, then{' '}
          <strong>Add to Home Screen</strong>.
        </p>
      </div>
    );
  }

  return null;
}
