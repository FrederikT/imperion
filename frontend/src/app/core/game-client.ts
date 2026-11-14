import { Injectable, InjectionToken, computed, inject, signal } from '@angular/core';
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import {
  AttachResponse,
  CreateGameResponse,
  GameAction,
  GameEvent,
  PlayerView,
  SeatRequest,
  StateChangedMessage,
  SubmitResponse,
} from './protocol';

/** Minimale Schnittstelle der SignalR-Verbindung (für Tests austauschbar). */
export interface HubLike {
  start(): Promise<void>;
  stop(): Promise<void>;
  invoke<T>(method: string, ...args: unknown[]): Promise<T>;
  on(method: string, handler: (...args: never[]) => void): void;
  onreconnected(handler: () => void): void;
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

export type ConnectionState = 'disconnected' | 'connecting' | 'connected';

/**
 * Kapselt die Verbindung zum Hub (ARCHITECTURE §2.4). Wendet `StateChanged` nur in Versionsreihenfolge an; bei einer
 * Lücke wird der Snapshot geladen (ADR-0002). Nach einem Reconnect bindet er sich erneut an die Partie.
 */
@Injectable({ providedIn: 'root' })
export class GameClient {
  private readonly createHub = inject(HUB_FACTORY);
  private hub: HubLike | null = null;
  private starting: Promise<HubLike> | null = null;
  private attached: { gameId: string; tokens: string[] } | null = null;

  readonly state = signal<ConnectionState>('disconnected');
  readonly view = signal<PlayerView | null>(null);
  readonly seats = signal<number[]>([]);
  /** Ereignisse der zuletzt angewendeten Version (für Protokoll und Animationen). */
  readonly lastEvents = signal<GameEvent[]>([]);
  readonly log = signal<GameEvent[]>([]);
  readonly error = signal<string | null>(null);

  readonly currentPlayer = computed(() => {
    const v = this.view();
    return v ? (v.players.find((p) => p.id === v.currentPlayer) ?? null) : null;
  });

  /** Ob diese Verbindung den aktiven Sitz hält (Hotseat: alle Sitze). */
  readonly canAct = computed(() => {
    const v = this.view();
    return !!v && v.phase !== 'gameOver' && this.seats().includes(v.currentPlayer);
  });

  async createGame(seats: SeatRequest[], seed?: number): Promise<CreateGameResponse> {
    const hub = await this.connect();
    return hub.invoke<CreateGameResponse>('CreateGame', { seats, seed: seed ?? null });
  }

  async attach(gameId: string, tokens: string[]): Promise<AttachResponse> {
    const hub = await this.connect();
    const response = await hub.invoke<AttachResponse>('Attach', gameId, tokens);
    if (response.ok && response.view) {
      this.attached = { gameId, tokens };
      this.seats.set(response.seats);
      this.view.set(response.view);
      this.error.set(null);
    } else {
      this.error.set(response.errorCode ?? 'session.notAuthorized');
    }
    return response;
  }

  /** Sendet eine Aktion für den aktiven Sitz mit neuer actionId und der Version der aktuellen Sicht. */
  async submit(action: GameAction): Promise<SubmitResponse> {
    const view = this.view();
    if (!this.hub || !this.attached || !view) {
      throw new Error('Nicht mit einer Partie verbunden.');
    }
    const response = await this.hub.invoke<SubmitResponse>(
      'SubmitAction',
      this.attached.gameId,
      view.currentPlayer,
      crypto.randomUUID(),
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

  async disconnect(): Promise<void> {
    await this.hub?.stop();
    this.hub = null;
    this.starting = null;
    this.attached = null;
    this.state.set('disconnected');
  }

  /** ADR-0002: nur die direkt folgende Version anwenden, ältere ignorieren, bei einer Lücke den Snapshot laden. */
  applyStateChanged(message: StateChangedMessage): void {
    const current = this.view();
    if (current && message.version <= current.version) {
      return;
    }
    if (current && message.version !== current.version + 1) {
      void this.reloadSnapshot();
      return;
    }
    this.view.set(message.view);
    this.lastEvents.set(message.events);
    this.log.update((log) => [...log, ...message.events].slice(-200));
  }

  private async reloadSnapshot(): Promise<void> {
    if (!this.hub || !this.attached) {
      return;
    }
    const snapshot = await this.hub.invoke<PlayerView | null>('GetSnapshot', this.attached.gameId);
    if (snapshot) {
      this.view.set(snapshot);
    }
  }

  private connect(): Promise<HubLike> {
    if (this.hub) {
      return Promise.resolve(this.hub);
    }
    this.starting ??= (async () => {
      this.state.set('connecting');
      const hub = this.createHub();
      hub.on('StateChanged', (message: StateChangedMessage) => this.applyStateChanged(message));
      hub.onreconnected(() => {
        if (this.attached) {
          void this.attach(this.attached.gameId, this.attached.tokens);
        }
      });
      try {
        await hub.start();
      } catch (e) {
        this.state.set('disconnected');
        this.starting = null;
        throw e;
      }
      this.hub = hub;
      this.state.set('connected');
      return hub;
    })();
    return this.starting;
  }
}
