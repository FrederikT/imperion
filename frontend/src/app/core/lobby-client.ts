import { Injectable, InjectionToken, computed, inject, signal } from '@angular/core';
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { ConnectionState, HubLike } from './game-client';
import { GameOptions } from './protocol';
import { ChatMessage, ChatResponse } from '../chat/chat-panel';

/** Sitz einer Lobby (Server: LobbySeatView); `id` ist eine stabile, nicht geheime Kennung. */
export interface LobbySeat {
  index: number;
  id: string;
  name: string;
  kind: 'human' | 'ai';
  colorId: number;
  ready: boolean;
  leader: boolean;
  /** Würfelstil (F-67), `null` = Standard */
  dice?: string | null;
  /** Kartenmuster (E-44), `null`/fehlend = Standard des Sitzes */
  pattern?: string | null;
}

export interface LobbyView {
  id: string;
  code: string;
  public: boolean;
  options: GameOptions;
  seats: LobbySeat[];
  /** Gesetzt, sobald die Partie gestartet ist. */
  gameId: string | null;
  /** Steigt mit jeder Änderung; ältere Stände werden verworfen. */
  version: number;
}

export interface LobbySummary {
  id: string;
  code: string;
  leader: string;
  seats: number;
  options: GameOptions;
}

export interface LobbyResponse {
  ok: boolean;
  lobby: LobbyView | null;
  seat: number;
  token: string | null;
  errorCode: string | null;
  message: string | null;
}

export interface LobbyActionResponse {
  ok: boolean;
  errorCode: string | null;
  message: string | null;
}

/** Mitgliedschaft auf diesem Gerät: Token (geheim) und Sitzkennung. */
export interface Membership {
  lobbyId: string;
  token: string;
  seatId: string;
}

export const LOBBY_HUB_FACTORY = new InjectionToken<() => HubLike>('LOBBY_HUB_FACTORY', {
  providedIn: 'root',
  factory: () => () =>
    new HubConnectionBuilder()
      .withUrl('/hubs/lobby')
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build(),
});

const PREFIX = 'conquer.lobby.';

/** Deutsche Texte zu Fehlercodes der Lobby. */
export const LOBBY_ERRORS: Record<string, string> = {
  'lobby.notFound': 'Keine Lobby mit diesem Code.',
  'lobby.full': 'Die Lobby ist voll.',
  'lobby.started': 'Die Partie hat schon begonnen.',
  'lobby.invalidName': 'Bitte einen Namen mit höchstens 15 Zeichen angeben.',
  'lobby.colorTaken': 'Die Farbe ist schon vergeben.',
  'lobby.invalidColor': 'Unbekannte Farbe.',
  'lobby.notMember': 'Du bist nicht (mehr) in dieser Lobby.',
  'lobby.notLeader': 'Das darf nur die Lobby-Leitung.',
  'lobby.tooFew': 'Mindestens zwei Sitze sind nötig.',
  'lobby.notReady': 'Noch nicht alle sind bereit.',
  'lobby.unknownSeat': 'Diesen Sitz gibt es nicht.',
  'lobby.tooMany': 'Zu viele offene Lobbys, bitte später erneut versuchen.',
  'lobby.invalidOptions': 'Die neutrale Armee gibt es nur bei genau zwei Sitzen.',
  'game.fixedSeedNotAllowed': 'Ein fester Seed ist nur in der Entwicklung erlaubt.',
  'rate.limited': 'Zu viele Anfragen, bitte kurz warten.',
};

export const lobbyErrorText = (code: string | null | undefined) =>
  code ? (LOBBY_ERRORS[code] ?? `Aktion abgelehnt (${code}).`) : null;

/**
 * Verbindung zum Lobby-Hub (`/hubs/lobby`, ADR-0006). Hält die Lobby dieses Geräts als Signal; Änderungen kommen als
 * `LobbyChanged`. Das Mitgliedstoken liegt im `localStorage` und wird nach dem Start zum Sitzungstoken der Partie.
 */
@Injectable({ providedIn: 'root' })
export class LobbyClient {
  private readonly createHub = inject(LOBBY_HUB_FACTORY);
  private hub: HubLike | null = null;
  private starting: Promise<HubLike> | null = null;

  readonly state = signal<ConnectionState>('disconnected');
  readonly lobby = signal<LobbyView | null>(null);
  readonly membership = signal<Membership | null>(null);
  /** Die Lobby wurde aufgelöst oder dieser Sitz entfernt. */
  readonly closed = signal(false);
  /** Chat der aktuellen Lobby (nur neue Nachrichten, höchstens 100, F-10). */
  readonly chat = signal<ChatMessage[]>([]);

  /** Eigener Sitz in der aktuellen Sicht (über die stabile Kennung). */
  readonly me = computed(() => {
    const m = this.membership();
    return this.lobby()?.seats.find((s) => s.id === m?.seatId) ?? null;
  });

  async create(name: string, colorId: number, isPublic: boolean, options?: GameOptions) {
    const hub = await this.connect();
    const r = await hub.invoke<LobbyResponse>('CreateLobby', {
      name,
      colorId,
      public: isPublic,
      options: options ?? null,
    });
    this.accept(r);
    return r;
  }

  async join(code: string, name: string) {
    const hub = await this.connect();
    const r = await hub.invoke<LobbyResponse>('JoinLobby', code, name);
    this.accept(r);
    return r;
  }

  /** Bindet dieses Gerät erneut an eine Lobby, deren Token es kennt (Neuladen). */
  async attach(lobbyId: string): Promise<LobbyResponse | null> {
    // Erst die Mitgliedschaft im Speicher (Wiederverbinden, auch ohne localStorage), sonst die gespeicherte (Neuladen)
    const current = this.membership();
    const saved = current?.lobbyId === lobbyId ? current : this.loadMembership(lobbyId);
    if (!saved) {
      return null;
    }
    const hub = await this.connect();
    const r = await hub.invoke<LobbyResponse>('AttachLobby', lobbyId, saved.token);
    if (r.ok && r.lobby) {
      this.membership.set(saved);
      this.closed.set(false);
      this.lobby.set(r.lobby);
    } else if (r.errorCode === 'lobby.notMember' || r.errorCode === 'lobby.notFound') {
      // Während der Unterbrechung entfernt oder aufgelöst
      this.removeStored(lobbyId);
      if (current?.lobbyId === lobbyId) {
        this.closed.set(true);
      }
    }
    return r;
  }

  async list() {
    const hub = await this.connect();
    return hub.invoke<LobbySummary[]>('ListLobbies');
  }

  /** Chatnachricht an alle Mitglieder (F-10). */
  sendChat = (text: string) => this.call<ChatResponse>('SendChat', text);

  setReady = (ready: boolean) => this.act('SetReady', ready);
  setColor = (colorId: number) => this.act('SetColor', colorId);
  setDice = (dice: string | null) => this.act('SetDice', dice);
  setPattern = (pattern: string | null) => this.act('SetPattern', pattern);
  setOptions = (options: GameOptions) => this.act('SetOptions', options);
  addAi = () => this.act('AddAi');
  removeSeat = (seatId: string) => this.act('RemoveSeat', seatId);
  start = (seed?: number) => this.act('StartLobby', seed ?? null);

  async leave(): Promise<LobbyActionResponse> {
    const r = await this.act('LeaveLobby');
    if (r.ok) {
      this.forget();
    }
    return r;
  }

  /** Mitgliedschaft vergessen (nach dem Verlassen oder wenn die Partie begonnen hat). */
  forget(): void {
    const m = this.membership();
    if (m) {
      this.removeStored(m.lobbyId);
    }
    this.membership.set(null);
    this.lobby.set(null);
  }

  private removeStored(lobbyId: string): void {
    try {
      localStorage.removeItem(PREFIX + lobbyId);
    } catch {
      // ignorieren
    }
  }

  /** Entfernt oder aufgelöst: Anzeige sperren und das ungültige Token nicht aufbewahren (Review #48). */
  private markClosed(): void {
    this.closed.set(true);
    const m = this.membership();
    if (m) {
      this.removeStored(m.lobbyId);
    }
  }

  loadMembership(lobbyId: string): Membership | null {
    try {
      const raw = localStorage.getItem(PREFIX + lobbyId);
      const m = raw ? (JSON.parse(raw) as Partial<Membership>) : null;
      return m && typeof m.token === 'string' && typeof m.seatId === 'string'
        ? { lobbyId, token: m.token, seatId: m.seatId }
        : null;
    } catch {
      return null;
    }
  }

  private act(method: string, ...args: unknown[]): Promise<LobbyActionResponse> {
    return this.call<LobbyActionResponse>(method, ...args);
  }

  private async call<T extends { ok: boolean; errorCode: string | null }>(
    method: string,
    ...args: unknown[]
  ): Promise<T> {
    const m = this.membership();
    if (!m) {
      return { ok: false, errorCode: 'lobby.notMember', message: null } as unknown as T;
    }
    const hub = await this.connect();
    return hub.invoke<T>(method, m.lobbyId, m.token, ...args);
  }

  private accept(r: LobbyResponse): void {
    if (!r.ok || !r.lobby || !r.token) {
      return;
    }
    const m: Membership = {
      lobbyId: r.lobby.id,
      token: r.token,
      seatId: r.lobby.seats[r.seat].id,
    };
    try {
      localStorage.setItem(
        PREFIX + m.lobbyId,
        JSON.stringify({ token: m.token, seatId: m.seatId }),
      );
    } catch {
      // Speicher nicht verfügbar: Mitgliedschaft gilt nur für diese Sitzung
    }
    this.membership.set(m);
    this.closed.set(false);
    this.chat.set([]);
    this.lobby.set(r.lobby);
  }

  private onChanged(lobby: LobbyView): void {
    const current = this.lobby();
    // Nach LobbyRemoved kann noch ein älteres LobbyChanged eintreffen: verwerfen (Review #47)
    if (
      this.closed() ||
      lobby.id !== this.membership()?.lobbyId ||
      (current && lobby.version <= current.version)
    ) {
      return; // fremde Lobby oder älterer Stand (Verteilung kann sich überholen)
    }
    this.lobby.set(lobby);
    // Entfernt: Die eigene Kennung kommt nicht mehr vor
    if (!lobby.seats.some((s) => s.id === this.membership()?.seatId)) {
      this.markClosed();
    }
  }

  private async connect(): Promise<HubLike> {
    if (this.hub) {
      return this.hub;
    }
    this.starting ??= (async () => {
      this.state.set('connecting');
      const hub = this.createHub();
      hub.on('LobbyChanged', (lobby: LobbyView) => this.onChanged(lobby));
      hub.on('ChatMessage', (message: ChatMessage) => {
        if (message.id === this.membership()?.lobbyId && !this.closed()) {
          this.chat.update((c) => [...c, message].slice(-100));
        }
      });
      hub.on('LobbyRemoved', (lobbyId: string) => {
        if (lobbyId === this.membership()?.lobbyId) {
          this.markClosed();
        }
      });
      hub.on('LobbyClosed', (lobbyId: string) => {
        if (lobbyId === this.membership()?.lobbyId) {
          this.markClosed();
        }
      });
      hub.onreconnecting(() => this.state.set('reconnecting'));
      hub.onreconnected(() => {
        this.state.set('connected');
        // Gruppe nach dem Wiederverbinden neu betreten und aktuellen Stand holen
        const m = this.membership();
        if (m) {
          this.attach(m.lobbyId).catch(() => this.state.set('disconnected'));
        }
      });
      hub.onclose(() => {
        // Wiederverbinden aufgegeben: nächste Aktion baut eine neue Verbindung auf (Review #48)
        if (this.hub === hub) {
          this.hub = null;
          this.starting = null;
        }
        this.state.set('disconnected');
      });
      await hub.start();
      this.state.set('connected');
      this.hub = hub;
      return hub;
    })();
    try {
      return await this.starting;
    } catch (e) {
      this.starting = null;
      this.state.set('disconnected');
      throw e;
    }
  }
}
