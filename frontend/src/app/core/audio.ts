import {
  DOCUMENT,
  DestroyRef,
  Injectable,
  InjectionToken,
  effect,
  inject,
  signal,
} from '@angular/core';
import { NavigationEnd, Router } from '@angular/router';
import { SettingsService } from './settings';

export type Track = 'menu' | 'game';

/** Musik (CC BY 4.0, Nennung auf der Credits-Seite, F-56); Dateien kommen per Build aus `assets/legacy/audio`. */
export const TRACKS: Record<Track, string> = {
  menu: 'audio/menuBackgroundMusic.mp3',
  game: 'audio/gameBackgroundMusic.mp3',
};

/** Kleinste Schnittstelle eines Audio-Elements (für Tests ersetzbar). */
export interface MusicPlayer {
  src: string;
  loop: boolean;
  volume: number;
  paused: boolean;
  play(): Promise<void>;
  pause(): void;
}

export const MUSIC_PLAYER = new InjectionToken<() => MusicPlayer>('MUSIC_PLAYER', {
  providedIn: 'root',
  factory: () => () => new Audio(),
});

/** Erzeugt den Klick-Klang (Web Audio, kein Legacy-Sound mit ungeklärter Lizenz). */
export const CLICK_SOUND = new InjectionToken<(volume: number) => void>('CLICK_SOUND', {
  providedIn: 'root',
  factory: () => {
    let context: AudioContext | null = null;
    return (volume: number) => {
      if (typeof AudioContext !== 'function') {
        return;
      }
      context ??= new AudioContext();
      const now = context.currentTime;
      const osc = context.createOscillator();
      const gain = context.createGain();
      osc.type = 'triangle';
      osc.frequency.setValueAtTime(880, now);
      osc.frequency.exponentialRampToValueAtTime(440, now + 0.05);
      gain.gain.setValueAtTime(0.25 * volume, now);
      gain.gain.exponentialRampToValueAtTime(0.0001, now + 0.06);
      osc.connect(gain).connect(context.destination);
      osc.start(now);
      osc.stop(now + 0.07);
    };
  },
});

/**
 * Musik und Klänge (F-33, F-34). Abgespielt wird erst nach der ersten Bedienung (Autoplay-Regeln der Browser);
 * Menümusik außerhalb, Spielmusik in einer Partie. Einstellungen aus {@link SettingsService}.
 */
@Injectable({ providedIn: 'root' })
export class AudioService {
  private readonly settings = inject(SettingsService);
  private readonly document = inject(DOCUMENT);
  private readonly createPlayer = inject(MUSIC_PLAYER);
  private readonly clickSound = inject(CLICK_SOUND);
  private player: MusicPlayer | null = null;
  private started = false;
  private readonly listeners = new AbortController();

  /** Erste Bedienung erfolgt: ab jetzt darf Ton laufen. */
  readonly unlocked = signal(false);
  readonly track = signal<Track>('menu');
  /** Musik läuft gerade. */
  readonly playing = signal(false);

  constructor() {
    effect(() => this.sync());
    inject(DestroyRef).onDestroy(() => {
      this.listeners.abort();
      this.player?.pause();
    });
  }

  /** Einmal beim Start der Anwendung: Bedienung abwarten, Wege beobachten, Klicks vertonen. */
  start(router: Router): void {
    if (this.started) {
      return;
    }
    this.started = true;
    const signal = this.listeners.signal;
    // Freigabe beim ersten Klick (auch per Tastatur ausgelöst). Erst „click“, damit eine Einstellung, die dieser Klick
    // ändert (z. B. Musik abwählen), vor dem ersten Abspielen gilt. Der Musikknopf gibt selbst frei (toggleMusic).
    this.document.addEventListener(
      'click',
      (e) => {
        if (!(e.target as Element | null)?.closest?.('.audio-control, .audio-inline')) {
          this.unlocked.set(true);
        }
      },
      { capture: true, signal },
    );
    this.document.addEventListener(
      'click',
      (e) => {
        const target = e.target as Element | null;
        if (target?.closest?.('button:not([disabled]):not([aria-disabled="true"]), a.button')) {
          this.click();
        }
      },
      { signal },
    );
    const navigation = router.events.subscribe((e) => {
      if (e instanceof NavigationEnd) {
        this.track.set(trackFor(e.urlAfterRedirects));
      }
    });
    signal.addEventListener('abort', () => navigation.unsubscribe());
  }

  /**
   * Musik an oder aus (Mediaplayer, F-34); wird gespeichert. Vor der ersten Freigabe zeigt der Knopf „aus“, ein Klick
   * startet die Musik dann (statt die gespeicherte Einstellung umzuschalten, Review #54).
   */
  toggleMusic(): void {
    if (!this.unlocked()) {
      this.unlocked.set(true);
      this.settings.update({ music: true });
      return;
    }
    this.settings.update({ music: !this.settings.settings().music });
  }

  click(): void {
    const s = this.settings.settings();
    if (this.unlocked() && s.sounds && s.volume > 0) {
      try {
        this.clickSound(s.volume);
      } catch {
        // Ton nicht verfügbar
      }
    }
  }

  private sync(): void {
    const s = this.settings.settings();
    const wanted = this.unlocked() && s.music && s.volume > 0;
    const src = TRACKS[this.track()];
    if (!wanted) {
      if (this.player && !this.player.paused) {
        this.player.pause();
      }
      this.playing.set(false);
      return;
    }
    this.player ??= this.createPlayer();
    const player = this.player;
    player.loop = true;
    player.volume = s.volume;
    const changed = !player.src.endsWith(src);
    if (changed) {
      player.src = src; // Wechsel Menü ↔ Partie: neuer Titel startet von vorn
    }
    if (changed || player.paused) {
      player.play().then(
        () => this.playing.set(true),
        () => this.playing.set(false), // vom Browser verweigert oder Datei fehlt
      );
    } else {
      this.playing.set(true);
    }
  }
}

/** Spielmusik in einer Partie, sonst Menümusik. */
export function trackFor(url: string): Track {
  return url.startsWith('/game/') ? 'game' : 'menu';
}
