import { Injectable, signal } from '@angular/core';

export type Theme = 'light' | 'dark';

const KEY = 'bankassist.theme';
const BAR_COLOUR: Record<Theme, string> = { light: '#0b2545', dark: '#0f1724' };

/** Light or dark colours. Follows the device setting until the user picks one, then remembers the choice. */
@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly system = matchMedia('(prefers-color-scheme: dark)');
  readonly theme = signal<Theme>(ThemeService.saved() ?? (this.system.matches ? 'dark' : 'light'));

  constructor() {
    this.apply(this.theme());
    this.system.addEventListener('change', (e) => {
      if (!ThemeService.saved()) this.set(e.matches ? 'dark' : 'light', false);
    });
  }

  toggle(): void {
    this.set(this.theme() === 'dark' ? 'light' : 'dark', true);
  }

  private set(theme: Theme, remember: boolean): void {
    if (remember) {
      try { localStorage.setItem(KEY, theme); } catch { /* private mode: the choice lasts for this visit only */ }
    }
    this.theme.set(theme);
    this.apply(theme);
  }

  private apply(theme: Theme): void {
    document.documentElement.classList.toggle('dark', theme === 'dark');
    document.querySelector('meta[name="theme-color"]')?.setAttribute('content', BAR_COLOUR[theme]);
  }

  private static saved(): Theme | null {
    try {
      const value = localStorage.getItem(KEY);
      return value === 'light' || value === 'dark' ? value : null;
    } catch {
      return null;
    }
  }
}
