import { describe, expect, it } from 'vitest';
import { captureInstallPrompt, getInstallPrompt, isIos, promptInstall, subscribeInstall } from './pwa';

describe('isIos', () => {
  it('recognises an iPhone and an iPad', () => {
    expect(isIos('Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X)', 'iPhone', 5)).toBe(true);
    expect(isIos('Mozilla/5.0 (iPad; CPU OS 18_0 like Mac OS X)', 'iPad', 5)).toBe(true);
  });

  it('recognises an iPad that says it is a Mac, but not a Mac', () => {
    expect(isIos('Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7)', 'MacIntel', 5)).toBe(true);
    expect(isIos('Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7)', 'MacIntel', 0)).toBe(false);
  });

  it('does not take Android or a desktop for iOS', () => {
    expect(isIos('Mozilla/5.0 (Linux; Android 15; Pixel 9)', 'Linux armv81', 5)).toBe(false);
    expect(isIos('Mozilla/5.0 (Windows NT 10.0; Win64; x64)', 'Win32', 0)).toBe(false);
  });
});

describe('the install prompt', () => {
  it('is kept when the browser offers it, shown on request and used once', async () => {
    const target = new EventTarget() as unknown as Window;
    captureInstallPrompt(target);
    let changes = 0;
    const stop = subscribeInstall(() => changes++);

    expect(getInstallPrompt()).toBeNull();
    expect(await promptInstall()).toBe('unavailable');

    let prompted = false;
    let prevented = false;
    const offer = Object.assign(new Event('beforeinstallprompt', { cancelable: true }), {
      prompt: async () => {
        prompted = true;
      },
      userChoice: Promise.resolve({ outcome: 'accepted' as const })
    });
    offer.preventDefault = () => {
      prevented = true;
    };
    target.dispatchEvent(offer);

    expect(prevented).toBe(true); // the browser's own mini-bar is held back until the person asks
    expect(getInstallPrompt()).not.toBeNull();
    expect(await promptInstall()).toBe('accepted');
    expect(prompted).toBe(true);
    expect(getInstallPrompt()).toBeNull();
    expect(changes).toBeGreaterThanOrEqual(2);
    stop();
  });

  it('is forgotten once the app is installed', () => {
    const target = new EventTarget() as unknown as Window;
    captureInstallPrompt(target);
    target.dispatchEvent(
      Object.assign(new Event('beforeinstallprompt'), {
        prompt: async () => {},
        userChoice: Promise.resolve({ outcome: 'dismissed' as const })
      })
    );
    expect(getInstallPrompt()).not.toBeNull();
    target.dispatchEvent(new Event('appinstalled'));
    expect(getInstallPrompt()).toBeNull();
  });
});
