import { Download, Share } from 'lucide-react';
import { useState, useSyncExternalStore } from 'react';
import { Button } from '@/components/ui/button';
import { useT } from '@/lib/i18n/use-t';
import { getInstallPrompt, isIos, isStandalone, promptInstall, subscribeInstall } from '@/lib/pwa';

/**
 * Putting the app on the home screen. Android and desktop browsers offer a real install; iPhone and iPad do not, so the steps are written out. Nothing shows
 * once the app is already running installed, or where the browser offers neither.
 */
export function InstallPrompt() {
  const offer = useSyncExternalStore(subscribeInstall, getInstallPrompt, () => null);
  const t = useT().pwa;
  const [done, setDone] = useState(false);
  const ios = isIos(navigator.userAgent, navigator.platform, navigator.maxTouchPoints);

  if (done || isStandalone()) return null;

  if (offer) {
    return (
      <div className="flex flex-wrap items-center justify-between gap-2 rounded-lg border p-3">
        <p className="text-sm">{t.install.text}</p>
        <Button
          size="sm"
          onClick={() => void promptInstall().then((outcome) => outcome === 'accepted' && setDone(true))}
        >
          <Download />
          {t.install.button}
        </Button>
      </div>
    );
  }

  if (ios) {
    return (
      <div className="space-y-1 rounded-lg border p-3 text-sm">
        <p className="font-medium">{t.ios.title}</p>
        <p className="text-muted-foreground">
          {t.ios.tap} <Share className="inline size-4 align-text-bottom" aria-label={t.ios.share} /> {t.ios.share}
          {t.ios.then} <strong>{t.ios.addToHome}</strong>.
        </p>
      </div>
    );
  }

  return null;
}
