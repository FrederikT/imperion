import { Injectable, InjectionToken, computed, inject, signal } from '@angular/core';
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import {
  AttachResponse,
  CreateGameResponse,
  GameOptions,
  GameAction,
  GameEvent,
  PlayerView,
  SeatRequest,
  StateChangedMessage,
  AiStalledMessage,
  PauseRequestEndedMessage,
  TurnDeadlineMessage,
  PauseRequestedMessage,
  PauseResponse,
  SeatSubstitutedMessage,
  SubmitResponse,
} from './protocol';
import { ChatMessage, ChatResponse } from '../chat/chat-panel';

/** Minimale Schnittstelle der SignalR-Verbindung (für Tests austauschbar). */
export interface HubLike {
  start(): Promise<void>;
  stop(): Promise<void>;
  invoke<T>(method: string, ...args: unknown[]): Promise<T>;
  on(method: string, handler: (...args: never[]) => void): void;
  onreconnecting(handler: () => void): void;
  onreconnected(handler: () => void): void;
  onclose(handler: () => void): void;
}

export const HUB_FACTORY = new InjectionToken<() => HubLike>('HUB_FACTORY', {
  providedIn: 'root',
  factory: () => () =>
    new HubConnectionBuilder()
      .withUrl('/hubs/game')
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build(),
});

export type ConnectionState = 'disconnected' | 'connecting' | 'connected' | 'reconnecting';

/** actionId: UUID; `crypto.randomUUID` gibt es nur in sicheren Kontexten, sonst aus `getRandomValues`. */
export function newActionId(): string {
  if (typeof crypto.randomUUID === 'function') {
    return crypto.randomUUID();
  }
  const b = crypto.getRandomValues(new Uint8Array(16));
  b[6] = (b[6] & 0x0f) | 0x40;
  b[8] = (b[8] & 0x3f) | 0x80;
  const h = [...b].map((x) => x.toString(16).padStart(2, '0')).join('');
  return `${h.slice(0, 8)}-${h.slice(8, 12)}-${h.slice(12, 16)}-${h.slice(16, 20)}-${h.slice(20)}`;
}

/**
 * Kapselt die Verbindung zum Hub (ARCHITECTURE §2.4). Eine Sicht wird nur übernommen, wenn sie neuer ist als die
 * aktuelle; `StateChanged` nur als direkte Folgeversion, bei einer Lücke wird (gebündelt) der Snapshot geladen
 * (ADR-0002). Nach einem Reconnect bindet er sich erneut an die Partie.
 */
@Injectable({ providedIn: 'root' })
export class GameClient {
  private readonly createHub = inject(HUB_FACTORY);
  private hub: HubLike | null = null;
  private starting: Promise<HubLike> | null = null;
  private attached: { gameId: string; tokens: string[] } | null = null;
  /** Partie, deren Attach gerade läuft (Pushes dürfen vor der Antwort kommen). */
  private attaching: string | null = null;
  private snapshotRequest: Promise<void> | null = null;
  private retryTimer: ReturnType<typeof setTimeout> | null = null;
  private retryAttempt = 0;
  /** Zählt Trennungen von Hand; ein Verbindungsaufbau oder Anbinden, das eine Trennung überholt hat, wird verworfen. */
  private generation = 0;

  /** Automatische Neuversuche laufen (Verbindung verloren, F-53). */
  readonly retrying = signal(false);
  /** Der Server ist wieder erreichbar, nimmt die Partie aber nicht mehr an (z. B. aufgeräumt): Fehlercode. */
  readonly lost = signal<string | null>(null);

  /** Abstände der automatischen Neuversuche nach endgültigem Verbindungsverlust (F-53), danach alle 30 s. */
  static readonly RETRY_DELAYS_MS = [2_000, 5_000, 10_000, 20_000, 30_000];

  readonly state = signal<ConnectionState>('disconnected');
  readonly view = signal<PlayerView | null>(null);
  readonly seats = signal<number[]>([]);
  /** Ereignisse der zuletzt angewendeten Version (für Protokoll und Animationen). */
  readonly lastEvents = signal<GameEvent[]>([]);
  readonly log = signal<GameEvent[]>([]);
  readonly error = signal<string | null>(null);
  /** Chat der angebundenen Partie (nur neue Nachrichten, höchstens 100, F-10). */
  readonly chat = signal<ChatMessage[]>([]);
  /** GR-S-14: Ende des laufenden Zugs (Geräteuhr, aus der Restzeit beim Empfang). */
  readonly turnDeadline = signal<{ seat: number; turn: number; endsAt: number } | null>(null);
  /** GR-P-01: offene Pause-Anfrage der Partie (Push `PauseRequested`). */
  readonly pauseRequest = signal<PauseRequestedMessage | null>(null);
  /** Letztes Ende einer Pause-Anfrage (für eine kurze Rückmeldung). */
  readonly pauseRequestEnded = signal<PauseRequestEndedMessage | null>(null);

  readonly currentPlayer = computed(() => {
    const v = this.view();
    return v ? (v.players.find((p) => p.id === v.currentPlayer) ?? null) : null;
  });

  /**
   * Ob diese Verbindung den aktiven Sitz bedient (Hotseat: alle menschlichen Sitze). KI-Sitze spielt der Server
   * (E-17); auch wenn das Gerät ihr Token hält, gibt es für sie keine Aktionen.
   */
  readonly canAct = computed(() => {
    const v = this.view();
    return (
      !!v &&
      v.phase !== 'gameOver' &&
      this.state() === 'connected' &&
      this.seats().includes(v.currentPlayer) &&
      v.players.find((p) => p.id === v.currentPlayer)?.kind !== 'ai'
    );
  });

  /** Ob gerade ein KI-Sitz am Zug ist (Anzeige „KI zieht …“). */
  readonly aiToMove = computed(() => {
    const v = this.view();
    return (
      !!v &&
      v.phase !== 'gameOver' &&
      v.players.find((p) => p.id === v.currentPlayer)?.kind === 'ai'
    );
  });

  private readonly stalled = signal<AiStalledMessage | null>(null);
  private readonly substitutedMessage = signal<SeatSubstitutedMessage | null>(null);

  /** Die KI spielt gerade den Zug eines abwesenden Menschen (F-55); gilt bis zum Ende dieses Zuges. */
  readonly substituted = computed(() => {
    const s = this.substitutedMessage();
    const v = this.view();
    return s?.active &&
      v &&
      v.turn === s.turn &&
      v.currentPlayer === s.seat &&
      v.phase !== 'gameOver'
      ? s
      : null;
  });

  /** Meldung „KI hängt“ (Issue #34), solange keine neuere Version eingetroffen ist und die KI noch am Zug ist. */
  readonly aiStalled = computed(() => {
    const s = this.stalled();
    const v = this.view();
    return s && v && v.version <= s.version && this.aiToMove() ? s : null;
  });

  async createGame(
    seats: SeatRequest[],
    seed?: number,
    options?: GameOptions,
  ): Promise<CreateGameResponse> {
    const hub = await this.connect();
    return hub.invoke<CreateGameResponse>('CreateGame', {
      seats,
      seed: seed ?? null,
      options: options ?? null,
    });
  }

  async attach(gameId: string, tokens: string[]): Promise<AttachResponse> {
    const hub = await this.connect();
    if (this.attached && this.attached.gameId !== gameId) {
      this.reset();
    }
    const generation = this.generation;
    this.attaching = gameId;
    const response = await hub
      .invoke<AttachResponse>('Attach', gameId, tokens)
      .finally(() => (this.attaching = null));
    if (generation !== this.generation) {
      return { ok: false, seats: [], view: null, errorCode: 'connection.closed' }; // inzwischen getrennt
    }
    if (response.ok && response.view) {
      this.attached = { gameId, tokens };
      this.setPauseRequest(null); // offene Anfragen gehen bei Neustart verloren; neue kommen per Push
      this.seats.set(response.seats);
      this.acceptView(response.view);
      this.error.set(null);
    } else {
      this.error.set(response.errorCode ?? 'session.notAuthorized');
    }
    return response;
  }

  /** GR-P: Pause beantragen, beantworten oder nach Ablauf weiterspielen (Hub-Methoden, ADR-0008). */
  async pause(
    method: 'RequestPause' | 'AnswerPause' | 'ResumeGame',
    ...args: unknown[]
  ): Promise<PauseResponse> {
    if (!this.attached) {
      return { ok: false, errorCode: 'session.notAuthorized' };
    }
    const hub = await this.connect();
    const response = await hub.invoke<PauseResponse>(method, this.attached.gameId, ...args);
    this.error.set(response.ok ? null : response.errorCode);
    if (response.errorCode === 'pause.noRequest') {
      this.setPauseRequest(null); // Anfrage gibt es auf dem Server nicht mehr
    }
    return response;
  }

  /** Chatnachricht an alle Geräte der Partie (F-10). */
  async sendChat(text: string): Promise<ChatResponse> {
    if (!this.attached) {
      return { ok: false, errorCode: 'session.notAuthorized' };
    }
    const hub = await this.connect();
    return hub.invoke<ChatResponse>('SendChat', this.attached.gameId, text);
  }

  /**
   * Sendet eine Aktion mit neuer actionId und der Version der aktuellen Sicht: für den aktiven Sitz oder
   * (Verteidigerwahl, GR-A-08) für `seat`.
   */
  async submit(action: GameAction, seat?: number): Promise<SubmitResponse> {
    const view = this.view();
    if (!this.hub || !this.attached || !view) {
      throw new Error('Nicht mit einer Partie verbunden.');
    }
    const response = await this.hub.invoke<SubmitResponse>(
      'SubmitAction',
      this.attached.gameId,
      seat ?? view.currentPlayer,
      newActionId(),
      view.version,
      action,
    );
    if (!response.accepted) {
      this.error.set(response.errorCode);
      if (response.errorCode === 'session.staleVersion') {
        await this.reloadSnapshot();
      }
    } else {
      this.error.set(null);
    }
    return response;
  }

  /**
   * Verbindet nach einem Abbruch neu und bindet sich mit denselben Tokens wieder an die Partie (F-53). Liefert, ob das
   * gelang; ohne angebundene Partie gibt es nichts zu tun.
   */
  async reconnect(): Promise<boolean> {
    this.clearRetry();
    const attached = this.attached;
    if (!attached) {
      return false;
    }
    let response: AttachResponse;
    try {
      response = await this.attach(attached.gameId, attached.tokens);
    } catch {
      this.scheduleRetry(); // Server noch nicht erreichbar
      return false;
    }
    if (response.ok) {
      this.retryAttempt = 0;
      this.retrying.set(false);
      return true;
    }
    if (this.attached !== attached) {
      return false; // inzwischen getrennt
    }
    // Server erreichbar, nimmt die Partie aber nicht mehr an: nicht endlos weiter versuchen (Review #52)
    const code = response.errorCode ?? 'session.notAuthorized';
    this.reset();
    this.lost.set(code);
    return false;
  }

  private scheduleRetry(): void {
    if (!this.attached || this.retryTimer) {
      return;
    }
    const delays = GameClient.RETRY_DELAYS_MS;
    const delay = delays[Math.min(this.retryAttempt, delays.length - 1)];
    this.retryAttempt++;
    this.retrying.set(true);
    this.retryTimer = setTimeout(() => {
      this.retryTimer = null;
      void this.reconnect();
    }, delay);
  }

  private clearRetry(): void {
    if (this.retryTimer) {
      clearTimeout(this.retryTimer);
      this.retryTimer = null;
    }
  }

  async disconnect(): Promise<void> {
    this.generation++;
    this.clearRetry();
    const hub = this.hub;
    this.hub = null;
    this.starting = null;
    this.reset();
    this.state.set('disconnected');
    await hub?.stop();
  }

  /** ADR-0002: nur die direkt folgende Version anwenden, ältere ignorieren, bei einer Lücke den Snapshot laden. */
  applyStateChanged(message: StateChangedMessage): void {
    const current = this.view();
    if (!current || !this.attached) {
      return; // noch nicht angebunden: die Attach-Antwort liefert den Stand
    }
    if (message.version <= current.version) {
      return;
    }
    if (message.version !== current.version + 1) {
      this.reloadSnapshot().catch(() => this.error.set('connection.lost'));
      return;
    }
    this.view.set(message.view);
    this.lastEvents.set(message.events);
    this.log.update((log) => [...log, ...message.events].slice(-200));
  }

  /** Übernimmt eine Sicht nur, wenn sie neuer ist (Attach-/Snapshot-Antwort kann nach einem Push ankommen). */
  private acceptView(next: PlayerView): void {
    const current = this.view();
    if (!current || current.gameId !== next.gameId || next.version > current.version) {
      this.view.set(next);
    }
  }

  private reset(): void {
    this.clearRetry();
    this.retryAttempt = 0;
    this.retrying.set(false);
    this.lost.set(null);
    this.attached = null;
    this.snapshotRequest = null;
    this.view.set(null);
    this.seats.set([]);
    this.lastEvents.set([]);
    this.log.set([]);
    this.error.set(null);
    this.stalled.set(null);
    this.substitutedMessage.set(null);
    this.chat.set([]);
    this.pauseRequest.set(null);
    this.pauseRequestEnded.set(null);
    this.turnDeadline.set(null);
    clearTimeout(this.pauseTimer);
    clearTimeout(this.pauseEndedTimer);
  }

  private pauseTimer?: ReturnType<typeof setTimeout>;
  private pauseEndedTimer?: ReturnType<typeof setTimeout>;

  /**
   * Offene Pause-Anfrage setzen; nach `expiresAt` verschwindet sie auch ohne Push (Neustart, verlorene Meldung),
   * damit kein Dialog hängen bleibt (Review #73).
   */
  private setPauseRequest(message: PauseRequestedMessage | null): void {
    clearTimeout(this.pauseTimer);
    this.pauseRequest.set(message);
    if (message) {
      const wait = Math.min(35_000, Math.max(0, Date.parse(message.expiresAt) - Date.now()) + 1000);
      this.pauseTimer = setTimeout(() => {
        if (this.pauseRequest()?.requestId === message.requestId) {
          this.pauseRequest.set(null);
        }
      }, wait);
    }
  }

  /** Rückmeldung zum Ende einer Anfrage; verschwindet nach einigen Sekunden. */
  private setPauseEnded(message: PauseRequestEndedMessage | null): void {
    clearTimeout(this.pauseEndedTimer);
    this.pauseRequestEnded.set(message);
    if (message) {
      this.pauseEndedTimer = setTimeout(() => this.pauseRequestEnded.set(null), 8000);
    }
  }

  private reloadSnapshot(): Promise<void> {
    if (!this.hub || !this.attached) {
      return Promise.resolve();
    }
    const hub = this.hub;
    const gameId = this.attached.gameId;
    this.snapshotRequest ??= hub
      .invoke<PlayerView | null>('GetSnapshot', gameId)
      .then((snapshot) => {
        if (snapshot && this.attached?.gameId === gameId) {
          this.acceptView(snapshot);
        }
      })
      .finally(() => (this.snapshotRequest = null));
    return this.snapshotRequest;
  }

  private connect(): Promise<HubLike> {
    if (this.hub) {
      return Promise.resolve(this.hub);
    }
    this.starting ??= (async () => {
      this.state.set('connecting');
      const hub = this.createHub();
      hub.on('StateChanged', (message: StateChangedMessage) => this.applyStateChanged(message));
      hub.on('ChatMessage', (message: ChatMessage) => {
        if (this.attached?.gameId === message.id) {
          this.chat.update((c) => [...c, message].slice(-100));
        }
      });
      hub.on('SeatSubstituted', (message: SeatSubstitutedMessage) => {
        if (this.attached?.gameId === message.gameId) {
          this.substitutedMessage.set(message);
        }
      });
      hub.on('TurnDeadline', (message: TurnDeadlineMessage) => {
        // Der Server meldet die Restzeit beim Anbinden; sie kann vor der Antwort auf Attach eintreffen
        if ((this.attached?.gameId ?? this.attaching) === message.gameId) {
          this.turnDeadline.set({
            seat: message.seat,
            turn: message.turn,
            endsAt: Date.now() + message.remainingSeconds * 1000,
          });
        }
      });
      hub.on('PauseRequested', (message: PauseRequestedMessage) => {
        if (this.attached?.gameId === message.gameId) {
          this.setPauseRequest(message);
          this.setPauseEnded(null);
        }
      });
      hub.on('PauseRequestEnded', (message: PauseRequestEndedMessage) => {
        if (this.attached?.gameId === message.gameId) {
          if (this.pauseRequest()?.requestId === message.requestId) {
            this.setPauseRequest(null);
          }
          this.setPauseEnded(message.reason === 'started' ? null : message);
        }
      });
      // Issue #60: Der Server hat Nachrichten an diese Verbindung verworfen; Stand neu laden
      hub.on('Resync', (message: { gameId: string }) => {
        if (this.attached?.gameId === message.gameId) {
          this.reloadSnapshot().catch(() => this.error.set('connection.lost'));
        }
      });
      hub.on('AiStalled', (message: AiStalledMessage) => {
        // Nur für die angebundene Partie: Beim Partiewechsel kann eine Meldung der vorigen noch eintreffen
        if (this.attached?.gameId === message.gameId) {
          this.stalled.set(message);
        }
      });
      hub.onreconnecting(() => this.state.set('reconnecting'));
      hub.onreconnected(() => {
        this.state.set('connected');
        // wie ein eigener Neuversuch: bei Transportfehler später erneut, bei abgelehnter Partie Ende (Review #52)
        void this.reconnect();
      });
      hub.onclose(() => {
        if (this.hub === hub) {
          this.hub = null;
          this.starting = null;
          this.state.set('disconnected');
          this.error.set('connection.lost');
          this.scheduleRetry(); // Wiederverbinden aufgegeben: selbst weiter versuchen, ohne Neuladen (F-53)
        }
      });
      const generation = this.generation;
      try {
        await hub.start();
      } catch (e) {
        if (generation === this.generation) {
          this.state.set('disconnected');
          this.starting = null;
        }
        throw e;
      }
      if (generation !== this.generation) {
        // während des Aufbaus getrennt (Seite verlassen): diese Verbindung nicht verwenden (Review #52)
        await hub.stop();
        throw new Error('connection.closed');
      }
      this.hub = hub;
      this.state.set('connected');
      return hub;
    })();
    return this.starting;
  }
}
