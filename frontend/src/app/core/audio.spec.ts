import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { AudioService, CLICK_SOUND, MUSIC_PLAYER, MusicPlayer, trackFor } from './audio';
import { DEFAULT_SETTINGS, SettingsService, parseSettings } from './settings';

class FakePlayer implements MusicPlayer {
  src = '';
  loop = false;
  volume = 1;
  paused = true;
  plays = 0;

  play(): Promise<void> {
    this.plays++;
    this.paused = false;
    return Promise.resolve();
  }

  pause(): void {
    this.paused = true;
  }
}

describe('parseSettings (F-36)', () => {
  it('falls back to the defaults for missing or broken values', () => {
    expect(parseSettings(null)).toEqual(DEFAULT_SETTINGS);
    expect(parseSettings('kaputt')).toEqual(DEFAULT_SETTINGS);
    expect(parseSettings('{"map":"mond"}').map).toBe('classic');
    expect(parseSettings('{"map":"antike"}').map).toBe('antike');
    expect(parseSettings('{"music":"ja","volume":7,"motion":"wild","theme":"lila"}')).toEqual({
      ...DEFAULT_SETTINGS,
      volume: 1,
    });
    expect(parseSettings('{"music":false,"sounds":false,"volume":0.2,"motion":"reduce"}')).toEqual({
      music: false,
      sounds: false,
      volume: 0.2,
      motion: 'reduce',
      theme: 'system',
      map: 'classic',
    });
    expect(parseSettings('{"music":false}').theme).toBe('system'); // Speicherstand vor F-65
    expect(parseSettings('{"theme":"dark"}').theme).toBe('dark');
    expect(parseSettings('{"theme":"light"}').theme).toBe('light');
  });
});

describe('SettingsService', () => {
  beforeEach(() => localStorage.clear());
  afterEach(() => {
    document.documentElement.removeAttribute('data-motion');
    document.documentElement.removeAttribute('data-theme');
    delete document.documentElement.dataset['mapStyle'];
  });

  it('stores changes and marks reduced motion on the root element', () => {
    const service = TestBed.inject(SettingsService);
    service.update({ motion: 'reduce', volume: 0.7 });
    TestBed.tick();

    expect(service.reducedMotion()).toBe(true);
    expect(document.documentElement.getAttribute('data-motion')).toBe('reduce');
    expect(parseSettings(localStorage.getItem('conquer.settings'))).toEqual({
      ...DEFAULT_SETTINGS,
      motion: 'reduce',
      volume: 0.7,
    });
  });

  it('styles menus after the chosen map unless a page shows another map (E-43)', () => {
    const service = TestBed.inject(SettingsService);
    const root = document.documentElement;
    service.update({ map: 'antike' });
    TestBed.tick();
    expect(root.dataset['mapStyle']).toBe('antike');

    service.mapInView.set('classic'); // z. B. Partie auf der modernen Karte
    TestBed.tick();
    expect(root.dataset['mapStyle']).toBeUndefined();

    service.mapInView.set(null);
    service.update({ map: 'classic' });
    TestBed.tick();
    expect(root.dataset['mapStyle']).toBeUndefined();
  });

  it('follows the system color scheme unless light or dark is chosen', () => {
    const listeners: ((e: { matches: boolean }) => void)[] = [];
    vi.stubGlobal('matchMedia', (query: string) => ({
      matches: query.includes('dark'),
      addEventListener: (_: string, l: (e: { matches: boolean }) => void) =>
        query.includes('dark') && listeners.push(l),
    }));
    try {
      const service = TestBed.inject(SettingsService);
      const theme = () => document.documentElement.getAttribute('data-theme');
      TestBed.tick();
      expect(theme()).toBe('dark');

      listeners.forEach((l) => l({ matches: false }));
      TestBed.tick();
      expect(theme()).toBe('light');

      service.update({ theme: 'dark' });
      TestBed.tick();
      expect(theme()).toBe('dark');

      service.update({ theme: 'system' });
      listeners.forEach((l) => l({ matches: true }));
      TestBed.tick();
      expect(theme()).toBe('dark');

      service.update({ theme: 'light' });
      TestBed.tick();
      expect(theme()).toBe('light');
    } finally {
      vi.unstubAllGlobals();
    }
  });
});

describe('AudioService (F-33, F-34)', () => {
  let player: FakePlayer;
  let clicks: number[];
  let audio: AudioService;
  let settings: SettingsService;

  beforeEach(() => {
    localStorage.clear();
    player = new FakePlayer();
    clicks = [];
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: MUSIC_PLAYER, useValue: () => player },
        { provide: CLICK_SOUND, useValue: (v: number) => clicks.push(v) },
      ],
    });
    audio = TestBed.inject(AudioService);
    settings = TestBed.inject(SettingsService);
    audio.start(TestBed.inject(Router));
  });

  it('stays silent until the first interaction, then plays the menu music', () => {
    TestBed.tick();
    expect(player.plays).toBe(0);
    audio.click();
    expect(clicks).toEqual([]);

    document.body.click();
    TestBed.tick();
    expect(player.plays).toBe(1);
    expect(player.src).toContain('menuBackgroundMusic.mp3');
    expect(player.loop).toBe(true);
    expect(player.volume).toBe(DEFAULT_SETTINGS.volume);
  });

  it('switches to the game music in a game and stops when music is turned off', () => {
    audio.unlocked.set(true);
    TestBed.tick();
    audio.track.set('game');
    TestBed.tick();
    expect(player.src).toContain('gameBackgroundMusic.mp3');
    expect(player.plays).toBe(2);

    audio.toggleMusic();
    TestBed.tick();
    expect(player.paused).toBe(true);
    expect(settings.settings().music).toBe(false);
  });

  it('plays a click for buttons only when sounds are on', () => {
    audio.unlocked.set(true);
    const button = document.createElement('button');
    document.body.appendChild(button);
    button.click();
    expect(clicks).toEqual([DEFAULT_SETTINGS.volume]);

    settings.update({ sounds: false });
    button.click();
    expect(clicks.length).toBe(1);
    button.remove();
  });

  it('starts the music when the music button is the first interaction (Review #54)', () => {
    audio.toggleMusic();
    TestBed.tick();
    expect(settings.settings().music).toBe(true);
    expect(player.plays).toBe(1);
  });

  it('applies a setting changed by the first click before playing', () => {
    const box = document.createElement('input');
    box.type = 'checkbox';
    box.checked = true;
    box.addEventListener('change', () => settings.update({ music: box.checked }));
    document.body.appendChild(box);
    box.click();
    TestBed.tick();
    expect(audio.unlocked()).toBe(true);
    expect(player.plays).toBe(0);
    box.remove();
  });

  it('retries after the browser refused to play and pauses at volume 0', async () => {
    let refuse = true;
    player.play = () => {
      player.plays++;
      if (refuse) {
        return Promise.reject(new Error('NotAllowedError'));
      }
      player.paused = false;
      return Promise.resolve();
    };
    audio.unlocked.set(true);
    TestBed.tick();
    await Promise.resolve();
    expect(audio.playing()).toBe(false);

    refuse = false;
    settings.update({ volume: 0.5 });
    TestBed.tick();
    await Promise.resolve();
    expect(audio.playing()).toBe(true);
    expect(player.volume).toBe(0.5);

    settings.update({ volume: 0 });
    TestBed.tick();
    expect(player.paused).toBe(true);
    expect(audio.playing()).toBe(false);
  });

  it('picks the track from the address', () => {
    expect(trackFor('/game/abc')).toBe('game');
    expect(trackFor('/')).toBe('menu');
    expect(trackFor('/lobby/x')).toBe('menu');
  });
});
