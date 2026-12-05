import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  computed,
  effect,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { GameClient } from '../core/game-client';
import { MapData, MapDataService } from '../core/map-data';
import { DicePicker } from '../shared/dice-picker';
import { MAP_PATTERNS, defaultPatternName } from '../map/world-map';
import {
  GameOptions,
  MAP_NAMES,
  MapId,
  PLACEMENT_STEPS,
  SeatKind,
  SeatRequest,
} from '../core/protocol';
import { TokenStore } from '../core/token-store';
import { SettingsService } from '../core/settings';
import { APP_NAME } from '../core/app-name';
import { onColor, playerColor } from '../core/theme';
import { playerSymbol } from '../map/world-map';
import { TitleHead } from '../shared/title-head';

export const MIN_PLAYERS = 2;
export const MAX_PLAYERS = 6;
export const MAX_NAME_LENGTH = 15;

interface SeatForm {
  name: string;
  kind: SeatKind;
  colorId: number;
  dice?: string | null;
  /** Kartenmuster (E-44), `null`/fehlend = Standard des Sitzes */
  pattern?: string | null;
}

/**
 * Fester Seed aus `?seed=` (nur für E2E-Tests und Fehlersuche). Der Server lehnt ihn ab, solange
 * `Conquer:AllowFixedSeed` aus ist; ungültige Werte werden ignoriert.
 */
export function parseSeed(raw: string | null): number | undefined {
  return raw && /^\d{1,15}$/.test(raw) ? Number(raw) : undefined;
}

/** Prüft die Eingaben wie der Server (F-06, F-07, GR-G-01); der Server bleibt maßgeblich. */
export function validateSeats(seats: SeatForm[]): string[] {
  const errors: string[] = [];
  if (seats.length < MIN_PLAYERS || seats.length > MAX_PLAYERS) {
    errors.push(`Es spielen ${MIN_PLAYERS} bis ${MAX_PLAYERS} Spieler.`);
  }
  seats.forEach((s, i) => {
    const name = s.name.trim();
    if (!name) {
      errors.push(`Spieler ${i + 1}: Name fehlt.`);
    } else if (name.length > MAX_NAME_LENGTH) {
      errors.push(`Spieler ${i + 1}: höchstens ${MAX_NAME_LENGTH} Zeichen.`);
    }
  });
  if (new Set(seats.map((s) => s.colorId)).size !== seats.length) {
    errors.push('Jede Farbe darf nur einmal vergeben werden.');
  }
  // E-20: mindestens ein Mensch (der Server prüft dasselbe)
  if (seats.length > 0 && !seats.some((s) => s.kind === 'human')) {
    errors.push('Mindestens ein Sitz muss ein Mensch sein.');
  }
  return errors;
}

/** Neue Hotseat-Partie (UI_DESIGN §1): Spieler, Farben, Mensch oder KI (E-20). */
@Component({
  selector: 'app-setup-page',
  imports: [RouterLink, TitleHead, DicePicker],
  templateUrl: './setup-page.html',
  styleUrl: './setup-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SetupPage {
  private readonly client = inject(GameClient);
  private readonly tokens = inject(TokenStore);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  readonly appName = APP_NAME;
  readonly symbol = playerSymbol;
  readonly maxName = MAX_NAME_LENGTH;
  readonly mapData = signal<MapData | null>(null);
  readonly seats = signal<SeatForm[]>([
    { name: 'Spieler 1', kind: 'human', colorId: 1 },
    { name: 'Spieler 2', kind: 'human', colorId: 2 },
    { name: 'Spieler 3', kind: 'human', colorId: 3 },
  ]);
  private readonly settingsService = inject(SettingsService);
  /** Regeloptionen (E-12); Karte vorbelegt aus den Einstellungen (E-43). */
  readonly options = signal<GameOptions>({
    map: this.settingsService.settings().map,
    victory: 'missions',
    cardValues: 'escalating',
    jokers: 'none',
    twoPlayer: 'noNeutral',
    fortify: 'connectedOnce',
  });
  readonly errors = computed(() => validateSeats(this.seats()));
  readonly busy = signal(false);
  readonly serverError = signal<string | null>(null);
  /** Fehler erst nach dem ersten Absendeversuch anzeigen; dann Fokus auf die Fehlerliste. */
  readonly showErrors = signal(false);
  private readonly errorRegion = viewChild<ElementRef<HTMLElement>>('errorRegion');

  nameInvalid(name: string): boolean {
    const n = name.trim();
    return !n || n.length > MAX_NAME_LENGTH;
  }

  constructor() {
    void inject(MapDataService)
      .load()
      .then((data) => this.mapData.set(data))
      .catch(() =>
        this.serverError.set('Kartendaten konnten nicht geladen werden. Läuft der Server?'),
      );
  }

  readonly mapPatterns = MAP_PATTERNS;
  readonly defaultPatternName = defaultPatternName;

  colorName(colorId: number): string {
    return this.mapData()?.colorName(colorId) ?? `Farbe ${colorId}`;
  }

  onColorHex(colorId: number): string {
    return onColor(this.colorHex(colorId));
  }

  colorHex(colorId: number): string {
    return playerColor(colorId);
  }

  readonly colorIds = [1, 2, 3, 4, 5, 6];
  /** E-46: Schrittgrößen der Startaufstellung. */
  readonly placementSteps = PLACEMENT_STEPS;
  /** Wählbare Karten (ADR-0009). */
  readonly mapChoices = Object.entries(MAP_NAMES) as [MapId, string][];

  update(index: number, patch: Partial<SeatForm>): void {
    this.seats.update((list) => list.map((s, i) => (i === index ? { ...s, ...patch } : s)));
  }

  addSeat(): void {
    this.seats.update((list) => {
      if (list.length >= MAX_PLAYERS) {
        return list;
      }
      const free = this.colorIds.find((c) => !list.some((s) => s.colorId === c)) ?? 1;
      return [...list, { name: `Spieler ${list.length + 1}`, kind: 'human', colorId: free }];
    });
  }

  removeSeat(index: number): void {
    this.seats.update((list) =>
      list.length > MIN_PLAYERS ? list.filter((_, i) => i !== index) : list,
    );
  }

  setOption<K extends keyof GameOptions>(key: K, value: GameOptions[K]): void {
    this.options.update((o) => ({ ...o, [key]: value }));
  }

  // Stil folgt der gewählten Karte, solange das Setup offen ist (E-43)
  private readonly showMapStyle = effect(() =>
    this.settingsService.mapInView.set(this.options().map ?? null),
  );
  private readonly resetMapStyle = inject(DestroyRef).onDestroy(() =>
    this.settingsService.mapInView.set(null),
  );

  async start(): Promise<void> {
    if (this.busy()) {
      return;
    }
    if (this.errors().length > 0) {
      this.showErrors.set(true);
      setTimeout(() => this.errorRegion()?.nativeElement.focus());
      return;
    }
    this.busy.set(true);
    this.serverError.set(null);
    try {
      const seats: SeatRequest[] = this.seats().map((s) => ({ ...s, name: s.name.trim() }));
      const seed = parseSeed(this.route.snapshot.queryParamMap.get('seed'));
      // Neutrale Armee nur bei 2 Spielern (GR-G-07); bei mehr Sitzen ist die Auswahl ausgeblendet
      const options = {
        ...this.options(),
        twoPlayer: seats.length === 2 ? this.options().twoPlayer : ('noNeutral' as const),
      };
      const created = await this.client.createGame(seats, seed, options);
      if (!created.ok) {
        this.serverError.set(created.message ?? created.errorCode ?? 'Unbekannter Fehler');
        return;
      }
      this.tokens.save(
        created.gameId,
        created.tokens,
        this.seats()
          .map((s) => s.name.trim())
          .join(', '),
      );
      await this.router.navigate(['/game', created.gameId]);
    } catch {
      this.serverError.set('Keine Verbindung zum Server.');
    } finally {
      this.busy.set(false);
    }
  }
}
