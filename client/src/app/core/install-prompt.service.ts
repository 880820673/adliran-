import { Injectable, signal } from '@angular/core';

export interface InstallPromptEvent extends Event {
  prompt: () => Promise<void>;
  userChoice: Promise<{ outcome: 'accepted' | 'dismissed'; platform: string }>;
}

declare global {
  interface Window {
    __adliranInstallPrompt?: InstallPromptEvent;
  }
}

function isStandalone(): boolean {
  return (
    window.matchMedia('(display-mode: standalone)').matches ||
    (navigator as Navigator & { standalone?: boolean }).standalone === true
  );
}

function isIosDevice(): boolean {
  return (
    /iphone|ipad|ipod/i.test(navigator.userAgent) ||
    (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1)
  );
}

/** نصب PWA: رویداد beforeinstallprompt را نگه می‌دارد و پنجرهٔ نصب سیستمی را باز می‌کند. */
@Injectable({ providedIn: 'root' })
export class InstallPromptService {
  readonly canInstall = signal(false);
  readonly installed = signal(false);
  readonly isIos = isIosDevice();

  private deferred: InstallPromptEvent | null = null;

  constructor() {
    if (typeof window === 'undefined') {
      return;
    }
    this.installed.set(isStandalone());
    window.addEventListener('beforeinstallprompt', this.capture);
    window.addEventListener('adliran-install-available', this.capture);
    window.addEventListener('appinstalled', this.markInstalled);
    if (window.__adliranInstallPrompt) {
      this.deferred = window.__adliranInstallPrompt;
      this.canInstall.set(true);
    }
  }

  async promptInstall(): Promise<boolean> {
    const deferred = this.deferred ?? window.__adliranInstallPrompt;
    if (!deferred) {
      return false;
    }
    this.deferred = null;
    window.__adliranInstallPrompt = undefined;
    this.canInstall.set(false);
    try {
      await deferred.prompt();
      const choice = await deferred.userChoice;
      if (choice.outcome === 'accepted') {
        this.markInstalled();
        return true;
      }
      return false;
    } catch {
      return false;
    }
  }

  private capture = (event: Event): void => {
    const deferred = (event as Partial<InstallPromptEvent>).prompt
      ? (event as InstallPromptEvent)
      : window.__adliranInstallPrompt;
    if (!deferred) {
      return;
    }
    if (event.cancelable) {
      event.preventDefault();
    }
    window.__adliranInstallPrompt = deferred;
    this.deferred = deferred;
    this.canInstall.set(true);
  };

  private markInstalled = (): void => {
    this.deferred = null;
    window.__adliranInstallPrompt = undefined;
    this.canInstall.set(false);
    this.installed.set(true);
  };
}
