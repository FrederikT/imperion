import { AudioControl } from '../shared/audio-control';
import {
  ChangeDetectionStrategy,
  DestroyRef,
  Component,
  OnDestroy,
  OnInit,
  computed,
  effect,
  inject,
  input,
  signal,
  untracked,
  viewChild,
  ElementRef,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { GameClient } from '../core/game-client';
import { CardSymbol, MapData, MapDataService } from '../core/map-data';
import {
  GameAction,
  GameEvent,
  GamePhase,
  MapId,
  PlayerSummary,
  PlayerView,
} from '../core/protocol';
import { SettingsService } from '../core/settings';
import { TokenStore } from '../core/token-store';
import { PatternDefs } from '../map/pattern-defs';
import { MapEffects, WorldMap, isNeutral, patternOf, symbolOf } from '../map/world-map';
import { PendingConquest, effectsFromEvents } from '../map/map-effects';
import { onColor, playerColor } from '../core/theme';
import { CARD_NAMES, describeEvent } from './event-text';
import { CardIcon } from './card-icon';
import { goalText, missionText } from './missions';
import { Selection, highlightTargets, select } from './interaction';
import { PlayPanel } from './play-panel';
import { HandPanel } from './hand-panel';
import { InventoryPanel, inventoryOf } from './inventory-panel';
import { ChatPanel } from '../chat/chat-panel';
import { PhaseBar } from './phase-bar';
import { PhaseBanner } from './phase-banner';
import { BattleRoll, BattleView } from './battle/battle-view';
import { DefenseDialog } from './defense-dialog';
import { PAUSE_MINUTES, PauseRequestDialog, PauseView } from './pause-dialog';

const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

export const PHASE_LABELS: Record<GamePhase, string> = {
  initialPlacement: 'Startaufstellung',
  reinforce: 'Verstärken',
  attack: 'Angreifen',
  occupy: 'Nachrücken',
  fortify: 'Bewegen',
  forcedTrade: 'Pflichttausch',
  gameOver: 'Spielende',
  awaitDefense: 'Verteidigung',
};

/**
 * Hotseat-Übergabe (UI_DESIGN §3, MULTIPLAYER §5): nach der Startaufstellung, wenn ein menschlicher Sitz dieses Geräts
 * an den Zug kommt und an diesem Gerät mehrere Menschen spielen. Wird bei jedem Wechsel des aktiven Sitzes und beim
 * ersten Laden geprüft, damit nach einem Neuladen keine fremde Hand sichtbar wird. In der Startaufstellung nur einmal je
 * Sitz und nur mit Missionen (`missionSeen`): Die Mission wird vor dem Setzen ausgeteilt (Anleitung 2016, E-45).
 */
export function needsHandover(
  view: PlayerView,
  seats: readonly number[],
  missionSeen: ReadonlySet<number> = new Set(),
): boolean {
  if (view.phase === 'gameOver' || !seats.includes(view.currentPlayer)) {
    return false;
  }
  if (view.turn === 0 && (!view.mission || missionSeen.has(view.currentPlayer))) {
    return false;
  }
  const current = view.players.find((p) => p.id === view.currentPlayer);
  return humansHere(view, seats) > 1 && current?.kind === 'human' && !current.eliminated;
}

/** Menschliche, nicht ausgeschiedene Sitze an diesem Gerät. */
const humansHere = (view: PlayerView, seats: readonly number[]) =>
  view.players.filter((p) => p.kind === 'human' && !p.eliminated && seats.includes(p.id)).length;

/** Deutsche Texte für abgelehnte Aktionen; unbekannte Codes werden roh angezeigt. */
export const ERROR_TEXTS: Record<string, string> = {
  'action.notYourTurn': 'Du bist nicht am Zug.',
  'action.wrongPhase': 'Diese Aktion passt nicht zur aktuellen Phase.',
  'action.notOwner': 'Das Land gehört dir nicht.',
  'action.invalidCount': 'Ungültige Anzahl.',
  'action.ownTarget': 'Eigene Länder kann man nicht angreifen.',
  'action.notAdjacent': 'Die Länder sind nicht benachbart.',
  'action.tooFewArmies': 'Zu wenige Einheiten.',
  'action.invalidDice': 'Ungültige Würfelzahl.',
  'action.notConnected': 'Die Länder sind nicht über eigene Länder verbunden.',
  'action.alreadyMoved': 'Nach einer Bewegung geht es nicht zurück zum Angriff.',
  'action.invalidSet': 'Diese Karten bilden keinen gültigen Satz.',
  'action.tradeRequired': 'Du musst zuerst Karten tauschen.',
  'action.sameTerritory': 'Quelle und Ziel sind dasselbe Land.',
  'action.cardNotInHand': 'Diese Karte ist nicht in deiner Hand.',
  'action.gameOver': 'Die Partie ist bereits beendet.',
  'action.invalidBonusTerritory': 'Für dieses Land gibt es keinen Kartenbonus.',
  'session.notAuthorized': 'Kein Zugriff auf diesen Sitz.',
  'session.unknownSeat': 'Unbekannter Sitz.',
  'session.unknownGame': 'Partie nicht gefunden.',
  'session.actionIdReused': 'Diese Aktion wurde bereits gesendet.',
  'session.invalidAction': 'Ungültige Aktion.',
  'session.aiSeat': 'Diesen Sitz spielt die KI.',
  'game.noHuman': 'Mindestens ein Sitz muss ein Mensch sein.',
  'action.unknownTerritory': 'Unbekanntes Land.',
  'action.unknownAction': 'Unbekannte Aktion.',
  'action.unknownPlayer': 'Unbekannter Spieler.',
  'action.mapMismatch': 'Die Karte passt nicht zur Partie.',
  'session.staleVersion': 'Der Spielstand hat sich geändert; bitte erneut versuchen.',
  'connection.lost': 'Keine Verbindung zum Server.',
  'action.paused': 'Die Partie ist pausiert.',
  'action.notPaused': 'Die Partie ist nicht pausiert.',
  'action.alreadyPaused': 'Die Partie ist bereits pausiert.',
  'action.pauseNotOver': 'Die Pause ist noch nicht vorbei.',
  'action.notVoter': 'Du kannst über die Pause nicht abstimmen.',
  'action.alreadyVoted': 'Du hast schon für das Weiterspielen gestimmt.',
  'pause.invalidDuration': 'Diese Pausendauer gibt es nicht.',
  'pause.requestPending': 'Es läuft schon eine Pause-Anfrage.',
  'pause.noRequest': 'Diese Pause-Anfrage gibt es nicht mehr.',
  'pause.cooldown': 'Nach einer Ablehnung kannst du erst in 5 Minuten wieder eine Pause anfragen.',
  'pause.hotseat': 'Am gemeinsamen Gerät gibt es keine Pause.',
  'pause.notVoter': 'Du kannst über die Pause nicht abstimmen.',
};

/** So lange bleibt ein beobachteter Kampf nach dem letzten Wurf offen (Rollen etwa 2 s, KI-Pause im Kampf 3 s). */
export const WATCHED_ROLL_MS = 6000;

/** So lange bleibt ein beobachteter Wurf vor dem nächsten Verteidigerdialog stehen (Rollen etwa 2 s, dann Ergebnis). */
export const DEFENSE_HOLD_MS = 4500;

/** Partie-Seite (UI_DESIGN §2): Status, Karte, Aktionen, Kampf, Protokoll, Übergabebildschirm, Spielende. */
@Component({
  selector: 'app-game-page',
  imports: [
    RouterLink,
    WorldMap,
    PatternDefs,
    PlayPanel,
    HandPanel,
    InventoryPanel,
    PhaseBar,
    PhaseBanner,
    BattleView,
    DefenseDialog,
    PauseRequestDialog,
    PauseView,
    ChatPanel,
    AudioControl,
    CardIcon,
  ],
  templateUrl: './game-page.html',
  styleUrl: './game-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class GamePage implements OnInit, OnDestroy {
  protected readonly client = inject(GameClient);
  private readonly tokens = inject(TokenStore);
  private readonly maps = inject(MapDataService);
  private readonly settingsService = inject(SettingsService);

  /** Dunkles Design aktiv; der Schalter in der Kopfzeile setzt die Einstellung „Darstellung“. */
  readonly dark = this.settingsService.dark;

  toggleTheme(): void {
    this.settingsService.update({ theme: this.dark() ? 'light' : 'dark' });
  }

  /** Routenparameter `:id` (withComponentInputBinding). */
  readonly id = input.required<string>();

  readonly mapData = signal<MapData | null>(null);
  readonly loadError = signal<string | null>(null);
  readonly view = this.client.view;
  readonly phaseLabel = computed(() => {
    const v = this.view();
    return v ? PHASE_LABELS[v.phase] : '';
  });

  private destroyed = false;

  readonly connectionLabel = computed(
    () =>
      ({
        connected: '',
        connecting: 'Verbinde …',
        reconnecting: 'Verbindung unterbrochen, verbinde neu …',
        disconnected: 'Keine Verbindung zum Server. Neuer Versuch läuft …',
      })[
        // während der Neuversuche gleichbleibend ansagen, nicht bei jedem Versuch „Verbinde …“
        this.client.retrying() && this.client.state() === 'connecting'
          ? 'disconnected'
          : this.client.state()
      ],
  );

  /** Partie beim Wiederverbinden nicht mehr verfügbar (F-53). */
  readonly lostText = computed(() => {
    const code = this.client.lost();
    if (!code) {
      return null;
    }
    return code === 'session.unknownGame'
      ? 'Die Partie ist auf dem Server nicht mehr vorhanden.'
      : 'Kein Zugriff mehr auf diese Partie.';
  });

  /** Knopf „Jetzt neu verbinden“; während eines Versuchs ohne Wirkung (bleibt fokussierbar). */
  reconnectNow(): void {
    if (this.client.state() !== 'connecting') {
      void this.client.reconnect();
    }
  }

  async ngOnInit(): Promise<void> {
    if (!GUID.test(this.id())) {
      this.loadError.set('Partie nicht gefunden.');
      return;
    }
    try {
      const tokens = this.tokens.load(this.id());
      if (tokens.length === 0) {
        this.loadError.set('Für diese Partie liegen auf diesem Gerät keine Zugangsdaten vor.');
        return;
      }
      const attached = await this.client.attach(this.id(), tokens);
      if (!attached.ok) {
        this.loadError.set(
          attached.errorCode === 'session.unknownGame'
            ? 'Partie nicht gefunden.'
            : 'Kein Zugriff auf diese Partie.',
        );
        return;
      }
    } catch {
      this.loadError.set('Keine Verbindung zum Server.');
      return;
    }
    // Die Partie bestimmt die Karte (ADR-0009); ohne Sicht keine Annahme über die Karte
    const mapId = this.client.view()?.mapId;
    if (!mapId) {
      return;
    }
    try {
      const data = await this.maps.load(mapId);
      if (!this.destroyed) {
        this.mapData.set(data);
        // Stil der Partie-Karte für die ganze Seite (E-34); beim Verlassen gilt wieder die Einstellung
        this.settingsService.mapInView.set(data.map.id as MapId);
      }
    } catch {
      this.loadError.set('Die Karte der Partie konnte nicht geladen werden.');
    }
  }

  ngOnDestroy(): void {
    this.destroyed = true;
    this.settingsService.mapInView.set(null);
    void this.client.disconnect();
  }

  /** Fokussiertes bzw. überfahrenes Land für die Infozeile (UI_DESIGN §2: unten mittig). */
  readonly focusedTerritory = signal<string | null>(null);

  readonly focusedInfo = computed(() => {
    const id = this.focusedTerritory();
    const v = this.view();
    const data = this.mapData();
    if (!id || !v || !data) {
      return null;
    }
    const t = v.territories.find((x) => x.id === id);
    const owner = v.players.find((p) => p.id === t?.owner);
    const continent = data.map.logic.territories.find((x) => x.id === id)?.continent ?? '';
    return {
      player: owner,
      name: data.territoryName(id),
      continent: data.continentName(continent),
      owner: !owner
        ? '–'
        : isNeutral(owner)
          ? 'Neutral'
          : `${owner.name} (${data.colorName(owner.colorId)})`,
      armies: t?.armies ?? 0,
    };
  });

  /** Legende: Symbol und Muster je Sitz wie auf der Karte (Unterscheidung ohne Farbe, UI_DESIGN §4). */
  readonly symbol = symbolOf;
  readonly pattern = patternOf;
  readonly patternName: Record<string, string> = {
    'p-none': 'ohne Muster',
    'p-stripes': 'Streifen',
    'p-dots': 'Punkte',
    'p-cross': 'Kreuze',
    'p-grid': 'Gitter',
    'p-wave': 'Wellen',
  };

  colorHex(colorId: number): string {
    return playerColor(colorId);
  }

  // ------------------------------------------------------------------ Spielablauf (7.8c)

  readonly selection = signal<Selection>({ source: null, target: null });
  readonly busy = signal(false);

  /** Hervorgehobene Länder (Bedienhilfe; der Server prüft jede Aktion). */
  readonly targets = computed(() => {
    const v = this.view();
    const data = this.mapData();
    return v && data && this.client.canAct() ? highlightTargets(v, data, this.selection()) : [];
  });

  /** Hotseat-Übergabe: zu Beginn eines Zuges verdeckt, bis der nächste Spieler bestätigt (MULTIPLAYER §5). */
  readonly handoverTo = signal<string | null>(null);
  private readonly handoverButton = viewChild<ElementRef<HTMLButtonElement>>('handoverButton');
  private readonly focusHandover = effect(() => this.handoverButton()?.nativeElement.focus());
  private lastTurnKey = '';

  /** Effekte der letzten Nachricht für die Karte (UI_ALTERNATIVEN §5); laufen auch bei KI-Zügen. */
  readonly mapEffects = signal<MapEffects>({ seq: 0, list: [] });
  private pendingConquest: PendingConquest | null = null;
  private eventsSeen = false;
  private readonly onEvents = effect(() => {
    const events = this.client.lastEvents();
    untracked(() => {
      // Beim Öffnen der Seite die Ereignisse der letzten Nachricht nicht noch einmal abspielen (Review #43)
      if (!this.eventsSeen) {
        this.eventsSeen = true;
        return;
      }
      // Leere Ereignisliste = Snapshot (Lücke, Neuverbindung): eine offene Eroberung ist nicht mehr verlässlich
      if (events.length === 0) {
        this.pendingConquest = null;
        return;
      }
      this.showDrawnCard(events);
      this.showWatchedRoll(events);
      const result = effectsFromEvents(events, this.pendingConquest);
      this.pendingConquest = result.pending;
      if (result.effects.length > 0) {
        this.mapEffects.update((m) => ({ seq: m.seq + 1, list: result.effects }));
      }
    });
  });
  private lastPhaseKey = '';

  /**
   * Eben gezogene eigene Karte (Feedback 05.12.2026). Nur ungeschwärzte `cardDrawn` kommen an, also nur die eigenen;
   * am gemeinsamen Gerät mit mehreren Menschen sieht der nächste Sitz sie geschwärzt, dann bleibt der Dialog aus.
   */
  readonly drawnCard = signal<{
    land: string;
    type: string;
    symbol: CardSymbol | undefined;
    player: PlayerSummary | undefined;
  } | null>(null);
  private readonly drawnCardButton = viewChild<ElementRef<HTMLButtonElement>>('drawnCardButton');
  private readonly focusDrawnCard = effect(() => this.drawnCardButton()?.nativeElement.focus());

  closeDrawnCard(): void {
    this.drawnCard.set(null);
    setTimeout(() => document.getElementById('panel-title')?.focus());
  }

  private showDrawnCard(events: readonly GameEvent[]): void {
    const drawn = events.find((e) => e.type === 'cardDrawn');
    const data = this.mapData();
    if (!drawn || !data) {
      return;
    }
    const id = String(drawn['cardId']);
    const symbol = data.card(id);
    this.drawnCard.set({
      land: symbol === 'joker' ? 'Joker' : data.territoryName(id),
      type: symbol && symbol !== 'joker' ? CARD_NAMES[symbol] : '',
      symbol,
      player: this.view()?.players.find((p) => p.id === drawn['playerId']),
    });
  }

  // ------------------------------------------------------------------ Kampfansicht und Ansage (10.4)

  /** Kampfansicht offen (über „Kampf beginnen“); beim Nachrücken immer offen. */
  readonly battleOpen = signal(false);
  /** Letzter Wurf des offenen Kampfes. */
  readonly battleRoll = signal<BattleRoll | null>(null);
  /** Ansage bei Phasen- und Zugwechsel (dekorativ). */
  readonly banner = signal<{ text: string; symbol: string; color: string; onColor: string } | null>(
    null,
  );

  /** Länder des Kampfes: beim Nachrücken aus der Sicht, sonst aus der Auswahl. */
  readonly battle = computed(() => {
    const v = this.view();
    // Am gemeinsamen Gerät wählt erst der Verteidiger (E-50); sein Dialog liegt dann allein oben
    if (!v || !this.client.canAct() || this.handoverTo() || this.defense()) {
      return null;
    }
    if (v.phase === 'occupy' && v.occupation) {
      return { from: v.occupation.from, to: v.occupation.to };
    }
    const s = this.selection();
    // GR-A-08: Während der Verteidiger wählt, bleibt die Kampfansicht des Angreifers offen
    return (v.phase === 'attack' || v.phase === 'awaitDefense') &&
      this.battleOpen() &&
      s.source &&
      s.target
      ? { from: s.source, to: s.target }
      : null;
  });

  /**
   * Verteidiger der letzten Eroberung des offenen Kampfes (aus dem Protokoll). Nach dem Neuladen im Nachrücken kennt
   * die Kampfansicht ihn sonst nicht mehr, denn das Land gehört dann schon dem Angreifer.
   */
  readonly battleDefender = computed(() => {
    const b = this.battle();
    const e = b
      ? [...this.client.log()]
          .reverse()
          .find((x) => x.type === 'territoryConquered' && x['to'] === b.to && x['from'] === b.from)
      : undefined;
    return e ? (e['defenderId'] as number) : null;
  });

  /** GR-A-08: offener Angriff auf einen Sitz dieses Geräts (online oder am gemeinsamen Gerät, E-50). */
  readonly defense = computed(() => {
    const v = this.view();
    const a = v?.phase === 'awaitDefense' ? v.pendingAttack : null;
    return a && this.client.seats().includes(a.defenderId) ? a : null;
  });

  /** Uhr für den Zug-Timer (einmal je Sekunde, nur wenn ein Limit läuft). */
  private readonly now = signal(Date.now());
  private readonly clockTick = setInterval(() => {
    if (this.client.turnDeadline()) {
      this.now.set(Date.now());
    }
  }, 1000);
  private readonly stopClock = inject(DestroyRef).onDestroy(() => {
    clearInterval(this.clockTick);
    clearTimeout(this.watchedRollTimer);
    clearTimeout(this.defenseHoldTimer);
  });

  /**
   * Kampf, den dieses Gerät nicht in der eigenen Kampfansicht führt (KI, andere Menschen, eigene Verteidigung; E-50,
   * E-53): Die Kampfansicht zeigt ihn im Zuschaumodus mit 3D-Würfeln und schließt {@link WATCHED_ROLL_MS} nach dem
   * letzten Wurf.
   */
  readonly watchedRoll = signal<{
    from: string;
    to: string;
    defenderId: number;
    roll: BattleRoll;
  } | null>(null);
  private watchedRollTimer: ReturnType<typeof setTimeout> | undefined;

  /**
   * Nach einem beobachteten Wurf wartet ein neuer Verteidigerdialog {@link DEFENSE_HOLD_MS}, damit Würfel und Verluste
   * der letzten Runde sichtbar bleiben (Feedback 06.12.2026, E-55). Das Zeitlimit des Servers läuft weiter.
   */
  private readonly defenseHold = signal(false);
  private defenseHoldTimer: ReturnType<typeof setTimeout> | undefined;
  readonly visibleDefense = computed(() => {
    const d = this.defense();
    const w = this.watchedRoll();
    // Nur ein Wurf auf genau diesen Angriff hält den Dialog zurück (Review #107)
    return this.defenseHold() && d && w && w.from === d.from && w.to === d.to ? null : d;
  });
  /** Seit wann der Angriff auf dieses Gerät offen ist: Der Dialog zeigt die Restzeit ab dann (Review #107). */
  private defenseSince = 0;
  private readonly trackDefense = effect(() => {
    const open = !!this.defense();
    untracked(() => {
      if (!open) {
        this.defenseSince = 0;
      } else if (!this.defenseSince) {
        this.defenseSince = Date.now();
      }
    });
  });
  readonly defenseElapsed = computed(() =>
    this.visibleDefense() && this.defenseSince
      ? Math.floor((Date.now() - this.defenseSince) / 1000)
      : 0,
  );

  /** Zuschaumodus nur, wenn hier gerade kein eigener Zug, Kampf, Verteidigerdialog oder Übergabeschirm offen ist. */
  readonly watchedBattle = computed(() =>
    this.client.canAct() || this.battle() || this.visibleDefense() || this.handoverTo()
      ? null
      : this.watchedRoll(),
  );

  /** Letzte beobachtete Runde auf das Land, das gerade verteidigt wird (Text für den Verteidigerdialog). */
  readonly previousDefense = computed(() => {
    const a = this.defense();
    const w = this.watchedRoll();
    return a && w && w.to === a.to && w.from === a.from ? w.roll : null;
  });

  closeWatchedRoll(): void {
    clearTimeout(this.watchedRollTimer);
    clearTimeout(this.defenseHoldTimer);
    this.watchedRoll.set(null);
    this.defenseHold.set(false);
  }

  private showWatchedRoll(events: readonly GameEvent[]): void {
    const roll = [...events].reverse().find((e) => e.type === 'diceRolled');
    const b = this.battle();
    // Eigene Angriffe zeigt die eigene Kampfansicht, auch wenn sie vor der Antwort geschlossen wurde (Review #105)
    if (
      !roll ||
      (b && roll['from'] === b.from && roll['to'] === b.to) ||
      this.client.seats().includes(roll['attackerId'] as number)
    ) {
      return;
    }
    this.watchedRoll.set({
      from: String(roll['from']),
      to: String(roll['to']),
      defenderId: roll['defenderId'] as number,
      roll: {
        attacker: roll['attackerDice'] as number[],
        defender: roll['defenderDice'] as number[],
        attackerLosses: roll['attackerLosses'] as number,
        defenderLosses: roll['defenderLosses'] as number,
      },
    });
    clearTimeout(this.watchedRollTimer);
    this.watchedRollTimer = setTimeout(() => this.watchedRoll.set(null), WATCHED_ROLL_MS);
    clearTimeout(this.defenseHoldTimer);
    this.defenseHold.set(true);
    this.defenseHoldTimer = setTimeout(() => this.defenseHold.set(false), DEFENSE_HOLD_MS);
  }

  /** GR-S-14: Restzeit des laufenden Zugs in Sekunden, nur für den Zug, für den der Server sie gemeldet hat. */
  readonly turnTimeLeft = computed(() => {
    const d = this.client.turnDeadline();
    const v = this.view();
    if (
      !d ||
      !v ||
      v.pause ||
      d.seat !== v.currentPlayer ||
      d.turn !== v.turn ||
      v.phase === 'gameOver'
    ) {
      return null;
    }
    const s = Math.max(0, Math.ceil((d.endsAt - this.now()) / 1000));
    return {
      text: `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`,
      spoken: `${Math.floor(s / 60)} Minuten ${s % 60} Sekunden`,
      own: this.client.canAct(),
      urgent: s <= 30,
    };
  });

  /** Einmalige Ansage für den eigenen Zug bei 60 und 30 s (WCAG 2.2.1, wie der Verteidigerdialog). */
  readonly turnTimeWarning = computed(() => {
    const left = this.turnTimeLeft();
    if (!left?.own) {
      return '';
    }
    const s = Math.ceil((this.client.turnDeadline()!.endsAt - this.now()) / 1000);
    return s <= 30
      ? 'Noch 30 Sekunden für deinen Zug.'
      : s <= 60
        ? 'Noch eine Minute für deinen Zug.'
        : '';
  });

  /** GR-P: laufende Pause (alle Geräte). */
  readonly pause = computed(() => this.view()?.pause ?? null);
  /** GR-P-01: Anfrage eines anderen, die dieses Gerät noch beantworten muss. */
  readonly pauseQuestion = computed(() => {
    const r = this.client.pauseRequest();
    const seat = this.client.seats()[0];
    return r && seat !== undefined && r.pending.includes(seat) ? r : null;
  });
  /** Eigene offene Anfrage (Statuszeile „Warte auf Zustimmung …“). */
  readonly ownPauseRequest = computed(() => {
    const r = this.client.pauseRequest();
    return r && r.seat === this.client.seats()[0] ? r : null;
  });
  readonly pauseMinutes = PAUSE_MINUTES;
  readonly pauseNames = computed(() => {
    const v = this.view();
    const r = this.ownPauseRequest();
    return v && r
      ? r.pending.map((id) => v.players.find((p) => p.id === id)?.name ?? '').join(', ')
      : '';
  });
  readonly pauseEndedText = computed(() => {
    switch (this.client.pauseRequestEnded()?.reason) {
      case 'rejected':
        return 'Die Pause wurde abgelehnt.';
      case 'expired':
        return 'Die Pause-Anfrage ist abgelaufen.';
      case 'failed':
        return 'Die Pause konnte nicht beginnen. Bitte erneut versuchen.';
      default:
        return '';
    }
  });

  /** Alles außer dem offenen Dialog ist inaktiv (Übergabe, Kampf, Verteidigung, Pause oder Ergebnis). */
  readonly blocked = computed(
    () =>
      !!this.handoverTo() ||
      !!this.battle() ||
      !!this.defense() ||
      !!this.pause() ||
      !!this.pauseQuestion() ||
      !!this.drawnCard() ||
      (!!this.winner() && !this.resultHidden()),
  );

  async requestPause(minutes: number, menu: HTMLDetailsElement): Promise<void> {
    if (this.busy() || this.ownPauseRequest()) {
      return;
    }
    this.closePauseMenu(menu);
    await this.pauseCall('RequestPause', minutes);
  }

  /** Menü schließen, Fokus auf „Pause“ (statt `<body>`); auch mit Escape. */
  closePauseMenu(menu: HTMLDetailsElement): void {
    if (menu.open) {
      menu.open = false;
      menu.querySelector('summary')?.focus();
    }
  }

  async answerPause(accept: boolean): Promise<void> {
    const r = this.pauseQuestion();
    if (r) {
      await this.pauseCall('AnswerPause', r.requestId, accept);
    }
  }

  async voteResume(): Promise<void> {
    const seat = this.client.seats()[0];
    if (seat === undefined) {
      return;
    }
    this.busy.set(true);
    try {
      await this.client.submit({ type: 'voteResume' }, seat);
    } catch {
      this.client.error.set('connection.lost');
    } finally {
      this.busy.set(false);
    }
  }

  async resumeGame(): Promise<void> {
    await this.pauseCall('ResumeGame');
  }

  private async pauseCall(
    method: 'RequestPause' | 'AnswerPause' | 'ResumeGame',
    ...args: unknown[]
  ): Promise<void> {
    this.busy.set(true);
    try {
      await this.client.pause(method, ...args);
    } catch {
      this.client.error.set('connection.lost');
    } finally {
      this.busy.set(false);
    }
  }

  /** Nach Pause oder Anfrage geht der Fokus aufs Aktionsfeld statt auf `<body>`. */
  private pauseWasOpen = false;
  private readonly onPauseClosed = effect(() => {
    const open = !!this.pause() || !!this.pauseQuestion();
    untracked(() => {
      if (this.pauseWasOpen && !open && !this.blocked()) {
        setTimeout(() => document.getElementById('panel-title')?.focus());
      }
      this.pauseWasOpen = open;
    });
  });

  /** Nach der Verteidigerwahl (oder dem Zeitlimit) geht der Fokus aufs Aktionsfeld statt auf `<body>`. */
  private defenseWasOpen = false;
  private readonly onDefenseClosed = effect(() => {
    const open = !!this.defense();
    untracked(() => {
      if (this.defenseWasOpen && !open) {
        setTimeout(() => document.getElementById('panel-title')?.focus());
      }
      this.defenseWasOpen = open;
    });
  });

  async chooseDefense(dice: number): Promise<void> {
    const a = this.defense();
    if (!a) {
      return;
    }
    this.busy.set(true);
    try {
      await this.client.submit({ type: 'chooseDefense', dice }, a.defenderId);
    } catch {
      this.client.error.set('connection.lost');
    } finally {
      this.busy.set(false);
    }
  }

  openBattle(): void {
    this.battleRoll.set(null);
    this.battleOpen.set(true);
  }

  attack(dice: number): void {
    const b = this.battle();
    if (b) {
      void this.submit({ type: 'attack', from: b.from, to: b.to, dice });
    }
  }

  retreat(): void {
    this.battleOpen.set(false);
    this.battleRoll.set(null);
    this.selection.set({ source: null, target: null });
  }

  /**
   * Schließt sich der Kampf (Rückzug, Nachrücken, Phasenwechsel), geht der Fokus aufs Aktionsfeld statt auf
   * `<body>` (Review #45).
   */
  private battleWasOpen = false;
  private readonly onBattleClosed = effect(() => {
    const open = !!this.battle();
    untracked(() => {
      if (this.battleWasOpen && !open && !this.handoverTo()) {
        setTimeout(() => document.getElementById('panel-title')?.focus());
      }
      this.battleWasOpen = open;
    });
  });

  private readonly onBattleRoll = effect(() => {
    const roll = [...this.client.lastEvents()].reverse().find((e) => e.type === 'diceRolled');
    untracked(() => {
      const b = this.battle();
      if (roll && b && roll['from'] === b.from && roll['to'] === b.to) {
        this.battleRoll.set({
          attacker: roll['attackerDice'] as number[],
          defender: roll['defenderDice'] as number[],
          attackerLosses: roll['attackerLosses'] as number,
          defenderLosses: roll['defenderLosses'] as number,
        });
      }
    });
  });

  /**
   * Ansage der letzten Version. Während KI-Züge laufen, schweigt die Live-Region (sonst käme alle 0,4 s eine Ansage,
   * Review #35); ist wieder ein Mensch am Zug, wird der Zugbeginn angesagt, das Protokoll enthält alle KI-Züge.
   */
  readonly announcement = computed(() =>
    this.client.aiToMove()
      ? ''
      : this.client
          .lastEvents()
          .map((e) => this.text(e))
          .filter((t): t is string => !!t)
          .join(' '),
  );
  /** Protokoll, neueste Zeile oben; Randfarbe des handelnden Spielers (Seekarte: Logbuch). */
  readonly logLines = computed(() => {
    const players = this.view()?.players ?? [];
    return this.client
      .log()
      .map((e) => {
        const text = this.text(e);
        const actor = (e['playerId'] ?? e['attackerId']) as number | undefined;
        const p = players.find((x) => x.id === actor);
        return text ? { text, color: this.colorOf(p) } : null;
      })
      .filter((x): x is { text: string; color: string } => !!x)
      .slice(-15)
      .reverse();
  });

  /** Bestand des Sitzes am Zug (Seekarte, F-62); Kartensymbole nur, wenn das Gerät für diesen Sitz handelt. */
  readonly inventory = computed(() => {
    const v = this.view();
    const data = this.mapData();
    return v && data ? inventoryOf(v, data, this.client.canAct()) : null;
  });

  /**
   * Chat nur online (F-10): Dieses Gerät hält genau einen Sitz, und es gibt weitere Menschen. Im Hotseat sitzen alle am
   * selben Gerät.
   */
  readonly showChat = computed(() => {
    const v = this.view();
    return (
      this.client.seats().length === 1 &&
      !!v &&
      v.players.filter((p) => p.kind === 'human').length > 1
    );
  });
  readonly mySeat = computed(() => String(this.client.seats()[0] ?? ''));
  readonly sendChat = (text: string) => this.client.sendChat(text);

  /** Anteil der Länder je Spieler (Tuschebalken in der Spielerliste). */
  share(territories: number): number {
    const total = this.view()?.territories.length ?? 0;
    return total > 0 ? territories / total : 0;
  }

  /** Farbe eines Sitzes; Neutrale und Unbekannte grau. */
  colorOf(p: PlayerSummary | undefined): string {
    return p && !isNeutral(p) ? playerColor(p.colorId) : playerColor(undefined);
  }

  /** Schriftfarbe auf der Farbe eines Sitzes. */
  onColorOf(p: PlayerSummary | undefined): string {
    return onColor(this.colorOf(p));
  }

  /** F-68: Fortschritt der eigenen Mission, nur solange die Mission angezeigt wird. */
  readonly missionGoals = computed(() => {
    const data = this.mapData();
    return this.ownMission() && data
      ? (this.view()?.missionProgress ?? []).map((g) => ({
          text: goalText(data, g),
          have: g.have,
          need: g.need,
          bar: g.kind !== 'eliminate',
          done: g.kind === 'eliminate' ? g.have === 0 : g.have >= g.need,
        }))
      : [];
  });

  /** Hinweis, wenn die Partie ohne Missionen läuft (Spieler suchen sonst vergeblich danach). */
  readonly noMissions = computed(() => {
    const v = this.view();
    return (
      !!v &&
      v.viewer !== null &&
      v.turn >= 1 &&
      v.phase !== 'gameOver' &&
      v.rules.victory !== 'missions'
    );
  });

  /**
   * Eigene Mission (GR-S-09). Im Hotseat erst nach der Übergabe sichtbar: Die Vorlage zeigt sie nur, solange kein
   * Übergabedialog offen ist, und die Sicht enthält nur die Mission des aktiven Sitzes. Schon in der Startaufstellung
   * sichtbar (E-45); spielen mehrere Menschen an diesem Gerät, dort nur im Setzschritt direkt nach der Übergabe.
   */
  readonly ownMission = computed(() => {
    const v = this.view();
    const data = this.mapData();
    if (!v?.mission || !data || v.phase === 'gameOver') {
      return null;
    }
    const hidden =
      v.turn === 0 &&
      humansHere(v, this.client.seats()) > 1 &&
      this.setupReveal() !== v.currentPlayer;
    return hidden ? null : missionText(data, v.mission);
  });

  /** Sitze, die ihre Mission in der Startaufstellung an diesem Gerät gesehen haben (je einmal, E-45). */
  private readonly missionSeen = new Set<number>();
  /** Sitz, dessen Mission im laufenden Setzschritt nach der Übergabe gezeigt wird. */
  private readonly setupReveal = signal<number | null>(null);

  /** GR-S-10: alle Missionen bei Spielende. */
  readonly revealedMissions = computed(() => {
    const v = this.view();
    const data = this.mapData();
    if (!v || !data) {
      return [];
    }
    return v.revealedMissions.map((m, id) => {
      const p = v.players.find((x) => x.id === id);
      return {
        player: p?.name ?? `Spieler ${id + 1}`,
        text: missionText(data, m),
        color: this.colorOf(p),
        onColor: this.onColorOf(p),
        symbol: this.symbol(p),
      };
    });
  });

  /** Sieger (Ergebnisdialog, Schritt 10.5); „Karte ansehen“ blendet den Dialog aus. */
  readonly winner = computed(() => {
    const v = this.view();
    return v?.winner != null ? (v.players.find((p) => p.id === v.winner) ?? null) : null;
  });
  readonly resultHidden = signal(false);
  private readonly resultAction = viewChild<ElementRef<HTMLElement>>('resultAction');
  private readonly focusResult = effect(() => this.resultAction()?.nativeElement.focus());
  /** Nach „Karte ansehen“ den Fokus auf „Ergebnis zeigen“ statt auf `<body>` (Review #46). */
  private readonly resultShow = viewChild<ElementRef<HTMLElement>>('resultShow');
  private readonly focusResultShow = effect(() => this.resultShow()?.nativeElement.focus());

  /** Ergebnisdialog: Escape blendet ihn aus (wie „Karte ansehen“), Tab bleibt im Dialog (UI_ALTERNATIVEN §3.6). */
  onResultKeydown(event: KeyboardEvent): void {
    if (event.key === 'Escape') {
      event.preventDefault();
      this.resultHidden.set(true);
    } else if (event.key === 'Tab') {
      const items = [
        ...(event.currentTarget as HTMLElement).querySelectorAll<HTMLElement>('a[href], button'),
      ];
      const first = items[0];
      const last = items[items.length - 1];
      if (event.shiftKey && document.activeElement === first) {
        event.preventDefault();
        last?.focus();
      } else if (!event.shiftKey && document.activeElement === last) {
        event.preventDefault();
        first?.focus();
      }
    }
  }

  private readonly onViewChange = effect(() => {
    const v = this.view();
    if (!v) {
      return;
    }
    // Übergabe bei jedem Wechsel des aktiven Sitzes (auch beim ersten Laden), siehe needsHandover
    const turnKey = `${v.turn}:${v.currentPlayer}`;
    if (v.phase === 'gameOver') {
      // Bei Spielende gibt es nichts mehr zu verdecken
      this.handoverTo.set(null);
    } else if (turnKey !== this.lastTurnKey) {
      this.setupReveal.set(null);
      if (needsHandover(v, this.client.seats(), this.missionSeen)) {
        this.handoverTo.set(v.players.find((p) => p.id === v.currentPlayer)?.name ?? null);
      }
      this.lastTurnKey = turnKey;
    }
    // Auswahl nach jeder Änderung von Phase oder aktivem Spieler zurücksetzen (z. B. Verstärken → Angreifen). In der
    // Startaufstellung ist jede Version eine eigene Setzaktion: Springt der Client nach schnellen KI-Zügen per Snapshot
    // über mehrere Versionen, sähe er sonst denselben Spieler wieder und behielte die alte Auswahl.
    // Die Verteidigerwahl (GR-A-08) gehört zum laufenden Angriff: kein Phasenwechsel für Auswahl und Ansage
    const phase = v.phase === 'awaitDefense' ? 'attack' : v.phase;
    const phaseKey = `${turnKey}:${phase}:${phase === 'initialPlacement' ? v.version : ''}`;
    if (phaseKey !== this.lastPhaseKey) {
      const first = this.lastPhaseKey === '';
      // Nach dem Nachrücken geht der Angriff weiter: keine neue Ansage
      const resumed = this.lastPhaseKey.startsWith(`${turnKey}:occupy`) && v.phase === 'attack';
      this.lastPhaseKey = phaseKey;
      this.selection.set({ source: null, target: null });
      // Nachrücken gehört zum offenen Kampf; jede andere Phase schließt ihn
      if (v.phase !== 'occupy') {
        this.battleOpen.set(false);
      }
      // Ansage bei Phasen- und Zugwechsel, nicht beim Laden, in der Startaufstellung und beim Nachrücken
      if (!first && !resumed) {
        this.announceTurn();
      }
    }
  });

  /** Name eines Sitzes für Hinweise. */
  seatName(seat: number): string {
    return this.view()?.players.find((p) => p.id === seat)?.name ?? `Spieler ${seat + 1}`;
  }

  /** Hinweis, wenn die KI nicht weiterkommt (Issue #34); Neuladen stößt sie erneut an. */
  stalledText(seat: number): string {
    const name = this.view()?.players.find((p) => p.id === seat)?.name ?? 'Die KI';
    return `${name} (KI) kommt nicht weiter, die Partie ist angehalten. Neu laden versucht den KI-Zug erneut.`;
  }

  readonly errorText = computed(() => {
    const code = this.client.error();
    return code ? (ERROR_TEXTS[code] ?? `Aktion abgelehnt (${code}).`) : null;
  });

  /** Übergabe bestätigen; danach Fokus auf die Aktionen statt auf <body>. */
  confirmHandover(): void {
    this.handoverTo.set(null);
    const v = this.view();
    if (v?.turn === 0) {
      this.missionSeen.add(v.currentPlayer);
      this.setupReveal.set(v.currentPlayer);
    }
    this.client.error.set(null); // Meldung des vorigen Spielers nicht weiterzeigen
    // Ist ein Kampf offen (Nachrücken nach dem Neuladen), geht der Fokus in den Dialog statt ins gesperrte Aktionsfeld
    setTimeout(() =>
      (
        document.querySelector<HTMLElement>('app-battle-view .primary') ??
        document.getElementById('panel-title')
      )?.focus(),
    );
    // Die Ansage zum Zugbeginn lief hinter dem Übergabeschleier: nach der Bestätigung zeigen (Review #45)
    this.announceTurn();
  }

  private announceTurn(): void {
    const v = this.view();
    if (v && !['initialPlacement', 'occupy', 'gameOver'].includes(v.phase)) {
      const p = v.players.find((x) => x.id === v.currentPlayer);
      this.banner.set({
        text: `${p?.name ?? ''} · ${PHASE_LABELS[v.phase]}`,
        symbol: this.symbol(p),
        color: this.colorOf(p),
        onColor: this.onColorOf(p),
      });
    }
  }

  onActivated(id: string): void {
    this.focusedTerritory.set(id);
    const v = this.view();
    const data = this.mapData();
    if (v && data && this.client.canAct() && !this.handoverTo()) {
      this.selection.set(select(v, data, this.selection(), id));
    }
  }

  async submit(action: GameAction): Promise<void> {
    this.busy.set(true);
    // Phase vor dem Senden festhalten: Der Server verteilt den neuen Stand vor der Antwort; nach der letzten
    // Setzaktion wäre die Sicht sonst schon in Zug 1 (Nachprüfung #35).
    const phaseAtSubmit = this.view()?.phase;
    try {
      const result = await this.client.submit(action);
      if (result.accepted) {
        // Nach dem Setzen die Quelle behalten (weitere Einheiten aufs selbe Land), außer in der Startaufstellung: Dort
        // ist jede Setzaktion abgeschlossen, und bei schnellen KI-Zügen kann die Antwort nach dem neuen Spielstand
        // ankommen; die Auswahl würde sonst das Zurücksetzen je Version wieder aufheben (Review #35).
        this.selection.update((s) =>
          action.type === 'attack'
            ? s
            : {
                source:
                  action.type === 'placeArmies' && phaseAtSubmit !== 'initialPlacement'
                    ? s.source
                    : null,
                target: null,
              },
        );
      }
    } catch {
      this.client.error.set('connection.lost');
    } finally {
      this.busy.set(false);
    }
  }

  private text(e: GameEvent): string | null {
    const v = this.view();
    const data = this.mapData();
    return v && data ? describeEvent(e, v.players, data) : null;
  }
}
