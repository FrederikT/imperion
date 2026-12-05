import { DOCUMENT, Injectable, computed, effect, inject, signal } from '@angular/core';
import { MapId } from './protocol';

/** Animationen: wie im Betriebssystem eingestellt (`prefers-reduced-motion`) oder immer reduziert. */
export type MotionSetting = 'system' | 'reduce';

/** Darstellung: wie im Betriebssystem (`prefers-color-scheme`), immer hell oder immer dunkel. */
export type ThemeSetting = 'system' | 'light' | 'dark';

/** Einstellungen dieses Geräts (F-36): Musik, Klänge, Lautstärke, Animationen. Sprache: nur Deutsch. */
export interface Settings {
  music: boolean;
  sounds: boolean;
  /** 0 … 1 */
  volume: number;
  motion: MotionSetting;
  theme: ThemeSetting;
  /** Karte (E-43): Stil der Menüs und Vorauswahl für neue Partien. */
  map: MapId;
}

export const DEFAULT_SETTINGS: Settings = {
  music: true,
  sounds: true,
  volume: 0.4,
  motion: 'system',
  theme: 'system',
  map: 'classic',
};

const KEY = 'conquer.settings';

/** Liest gespeicherte Einstellungen; Unbekanntes oder Ungültiges fällt auf den Standard zurück. */
export function parseSettings(raw: string | null): Settings {
  let parsed: unknown;
  try {
    parsed = raw ? JSON.parse(raw) : null;
  } catch {
    parsed = null;
  }
  const s = (parsed && typeof parsed === 'object' ? parsed : {}) as Partial<
    Record<keyof Settings, unknown>
  >;
  return {
    music: typeof s.music === 'boolean' ? s.music : DEFAULT_SETTINGS.music,
    sounds: typeof s.sounds === 'boolean' ? s.sounds : DEFAULT_SETTINGS.sounds,
    volume:
      typeof s.volume === 'number' && Number.isFinite(s.volume)
        ? Math.min(1, Math.max(0, s.volume))
        : DEFAULT_SETTINGS.volume,
    motion: s.motion === 'reduce' ? 'reduce' : 'system',
    theme: s.theme === 'light' || s.theme === 'dark' ? s.theme : 'system',
    map: s.map === 'antike' ? 'antike' : 'classic',
  };
}

/**
 * Hält die Einstellungen als Signal und speichert sie im `localStorage`. Setzt `data-motion="reduce"` am
 * Wurzelelement, damit die globalen Stile Animationen auch ohne Systemeinstellung abschalten, und
 * `data-theme="dark"` bzw. `"light"` für das Design.
 */
@Injectable({ providedIn: 'root' })
export class SettingsService {
  private readonly document = inject(DOCUMENT);
  private readonly systemReduced = signal(
    typeof matchMedia === 'function' && matchMedia('(prefers-reduced-motion: reduce)').matches,
  );

  private readonly systemDark = signal(
    typeof matchMedia === 'function' && matchMedia('(prefers-color-scheme: dark)').matches,
  );

  readonly settings = signal<Settings>(parseSettings(this.read()));

  /** Karte, deren Stil gerade gilt, weil eine Seite sie zeigt (Partie, Setup, Lobby); sonst die Einstellung. */
  readonly mapInView = signal<MapId | null>(null);

  /** Dunkles Design aktiv: eigene Einstellung oder, bei „wie im System“, die Systemeinstellung. */
  readonly dark = computed(() => {
    const theme = this.settings().theme;
    return theme === 'dark' || (theme === 'system' && this.systemDark());
  });

  /** Animationen reduzieren: eigene Einstellung oder Systemeinstellung. */
  readonly reducedMotion = computed(
    () => this.settings().motion === 'reduce' || this.systemReduced(),
  );

  constructor() {
    if (typeof matchMedia === 'function') {
      matchMedia('(prefers-reduced-motion: reduce)').addEventListener?.('change', (e) =>
        this.systemReduced.set(e.matches),
      );
      matchMedia('(prefers-color-scheme: dark)').addEventListener?.('change', (e) =>
        this.systemDark.set(e.matches),
      );
    }
    effect(() => {
      // immer gesetzt: „light“ schaltet auch den CSS-Rückfall auf die Systemeinstellung ab
      this.document.documentElement.setAttribute('data-theme', this.dark() ? 'dark' : 'light');
    });
    effect(() => {
      // Antike: eigener Stil für alle Seiten (E-34, E-43)
      const root = this.document.documentElement;
      if ((this.mapInView() ?? this.settings().map) === 'antike') {
        root.dataset['mapStyle'] = 'antike';
      } else {
        delete root.dataset['mapStyle'];
      }
    });
    effect(() => {
      const s = this.settings();
      const root = this.document.documentElement;
      if (s.motion === 'reduce') {
        root.setAttribute('data-motion', 'reduce');
      } else {
        root.removeAttribute('data-motion');
      }
      try {
        localStorage.setItem(KEY, JSON.stringify(s));
      } catch {
        // Speicher nicht verfügbar: gilt nur für diese Sitzung
      }
    });
  }

  update(patch: Partial<Settings>): void {
    this.settings.update((s) => parseSettings(JSON.stringify({ ...s, ...patch })));
  }

  private read(): string | null {
    try {
      return localStorage.getItem(KEY);
    } catch {
      return null;
    }
  }
}
