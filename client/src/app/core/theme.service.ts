import { Injectable, computed, signal } from '@angular/core';

export type Theme = 'light' | 'dark';

@Injectable({ providedIn: 'root' })
export class ThemeService {
  private static readonly key = 'adliran.theme';

  readonly theme = signal<Theme>(this.initial());
  readonly isDark = computed(() => this.theme() === 'dark');

  constructor() {
    this.apply(this.theme());
  }

  toggle() {
    this.set(this.isDark() ? 'light' : 'dark');
  }

  set(theme: Theme) {
    this.theme.set(theme);
    this.apply(theme);
    try {
      localStorage.setItem(ThemeService.key, theme);
    } catch {
      /* ذخیره‌سازی محلی در دسترس نیست. */
    }
  }

  private apply(theme: Theme) {
    document.documentElement.setAttribute('data-theme', theme);
  }

  private initial(): Theme {
    const attr = document.documentElement.getAttribute('data-theme');
    if (attr === 'dark' || attr === 'light') return attr;

    try {
      const saved = localStorage.getItem(ThemeService.key);
      if (saved === 'dark' || saved === 'light') return saved;
    } catch {
      /* ذخیره‌سازی محلی در دسترس نیست. */
    }

    return window.matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light';
  }
}
