import { DicePicker } from '../shared/dice-picker';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  OnInit,
  computed,
  effect,
  inject,
  input,
  signal,
  untracked,
} from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { LobbyClient, LobbySeat, lobbyErrorText } from '../core/lobby-client';
import { MapData, MapDataService } from '../core/map-data';
import { GameOptions, MAP_NAMES, MapId, PLACEMENT_STEPS } from '../core/protocol';
import { onColor, playerColor } from '../core/theme';
import { TokenStore } from '../core/token-store';
import { SettingsService } from '../core/settings';
import { MAP_PATTERNS, defaultPatternName, playerSymbol } from '../map/world-map';
import { ChatPanel } from '../chat/chat-panel';

/**
 * Lobby einer Online-Partie (M4, ADR-0006): Sitze mit Farbe, Art und Bereitschaft, eigene Farbe und Bereitschaft,
 * für die Leitung Regeln, KI-Sitze, Entfernen und Start. Ist die Partie gestartet, wird das Mitgliedstoken als
 * Sitzungstoken der Partie abgelegt und die Partie geöffnet.
 */
@Component({
  selector: 'app-lobby-page',
  imports: [RouterLink, ChatPanel, DicePicker],
  templateUrl: './lobby-page.html',
  styleUrl: './online-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LobbyPage implements OnInit {
  readonly id = input.required<string>();

  readonly client = inject(LobbyClient);
  private readonly tokens = inject(TokenStore);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly maps = inject(MapDataService);
  private readonly settingsService = inject(SettingsService);

  readonly colorIds = [1, 2, 3, 4, 5, 6];
  readonly mapData = signal<MapData | null>(null);
  readonly error = signal<string | null>(null);
  readonly loadError = signal<string | null>(null);
  readonly busy = signal(false);

  readonly lobby = this.client.lobby;
  readonly me = this.client.me;
  readonly isLeader = computed(() => !!this.me()?.leader);
  /** Neutrale Armee gewählt, aber nicht genau zwei Sitze: Start wäre abgelehnt (Review #48). */
  readonly neutralMismatch = computed(() => {
    const l = this.lobby();
    return !!l && l.options.twoPlayer === 'neutralArmy' && l.seats.length !== 2;
  });
  readonly canStart = computed(() => {
    const l = this.lobby();
    return (
      !!l &&
      l.seats.length >= 2 &&
      !this.neutralMismatch() &&
      l.seats.every((s) => s.kind === 'ai' || s.ready)
    );
  });

  constructor() {
    // Stil folgt der Karte der Lobby (E-43); beim Verlassen gilt wieder die Einstellung
    effect(() => this.settingsService.mapInView.set(this.lobby()?.options.map ?? null));
    inject(DestroyRef).onDestroy(() => this.settingsService.mapInView.set(null));
    // Partie gestartet: Mitgliedstoken wird Sitzungstoken (ADR-0006), dann in die Partie wechseln
    effect(() => {
      const gameId = this.lobby()?.gameId;
      const m = this.client.membership();
      if (gameId && m) {
        untracked(() => {
          const names =
            this.lobby()
              ?.seats.map((s) => s.name)
              .join(', ') ?? '';
          this.tokens.save(gameId, [m.token], `Online: ${names}`);
          this.client.forget();
          void this.router.navigate(['/game', gameId]);
        });
      }
    });
  }

  async ngOnInit(): Promise<void> {
    this.maps
      .load()
      .then((data) => this.mapData.set(data))
      .catch(() => undefined);
    if (this.lobby()?.id === this.id()) {
      return; // gerade angelegt oder beigetreten
    }
    try {
      const r = await this.client.attach(this.id());
      if (!r) {
        this.loadError.set('Auf diesem Gerät gibt es keine Mitgliedschaft in dieser Lobby.');
      } else if (!r.ok) {
        this.loadError.set(lobbyErrorText(r.errorCode));
      }
    } catch {
      this.loadError.set('Keine Verbindung zum Server.');
    }
  }

  readonly mapPatterns = MAP_PATTERNS;
  readonly defaultPatternName = defaultPatternName;

  colorName(colorId: number): string {
    return this.mapData()?.colorName(colorId) ?? `Farbe ${colorId}`;
  }

  colorHex = (colorId: number) => playerColor(colorId);
  onColorHex = (colorId: number) => onColor(playerColor(colorId));
  symbol = (seat: LobbySeat) => playerSymbol(seat.index);

  /** Farben, die ein anderer Sitz schon hat (Auswahl gesperrt). */
  taken(colorId: number): boolean {
    return !!this.lobby()?.seats.some((s) => s.colorId === colorId && s.id !== this.me()?.id);
  }

  setOption<K extends keyof GameOptions>(key: K, value: GameOptions[K]): void {
    const l = this.lobby();
    if (l) {
      void this.run(() => this.client.setOptions({ ...l.options, [key]: value }));
    }
  }

  readonly sendChat = (text: string) => this.client.sendChat(text);
  /** F-60: wählbare Zeit je Zug in Minuten (0 = aus), wie RuleSet.TurnTimeLimits. */
  readonly turnLimits = [0, 2, 5, 10] as const;
  /** E-46: Schrittgrößen der Startaufstellung. */
  readonly placementSteps = PLACEMENT_STEPS;
  placementName = (n: number | undefined) =>
    PLACEMENT_STEPS.find((s) => s[0] === (n ?? 1))?.[1] ?? `${n} je Schritt`;
  /** Wählbare Karten (ADR-0009). */
  readonly mapChoices = Object.entries(MAP_NAMES) as [MapId, string][];
  readonly mapName = (id: MapId | undefined): string => MAP_NAMES[id ?? 'classic'] ?? id ?? '';

  toggleReady = () => this.run(() => this.client.setReady(!this.me()?.ready));
  /** Abgelehnte Farbwahl: Auswahl auf den Stand der Lobby zurücksetzen (Review #48). */
  async setColor(event: Event): Promise<void> {
    const select = event.target as HTMLSelectElement;
    await this.run(() => this.client.setColor(+select.value));
    select.value = String(this.me()?.colorId ?? select.value);
  }
  setDice = (dice: string | null) => this.run(() => this.client.setDice(dice));
  setPattern = (pattern: string | null) => this.run(() => this.client.setPattern(pattern));
  addAi = () => this.run(() => this.client.addAi());
  remove = (seat: LobbySeat) => this.run(() => this.client.removeSeat(seat.id));

  start(): Promise<void> {
    const seed = Number(this.route.snapshot.queryParamMap.get('seed'));
    return this.run(() => this.client.start(Number.isInteger(seed) && seed > 0 ? seed : undefined));
  }

  async leave(): Promise<void> {
    await this.run(() => this.client.leave());
    if (!this.client.membership()) {
      await this.router.navigate(['/online']);
    }
  }

  private async run(call: () => Promise<{ ok: boolean; errorCode: string | null }>): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      const r = await call();
      if (!r.ok) {
        this.error.set(lobbyErrorText(r.errorCode));
      }
    } catch {
      this.error.set('Keine Verbindung zum Server.');
    } finally {
      this.busy.set(false);
    }
  }
}
