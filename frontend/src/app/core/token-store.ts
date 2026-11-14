import { Injectable } from '@angular/core';

const PREFIX = 'conquer.tokens.';
const LAST_GAME = 'conquer.lastGame';

/**
 * Sitzungstokens je Partie im localStorage (MULTIPLAYER §1). Fehler beim Zugriff (privater Modus, Sperre)
 * werden geschluckt; dann gilt die Partie nur für diese Sitzung.
 */
@Injectable({ providedIn: 'root' })
export class TokenStore {
  private readonly memory = new Map<string, string[]>();

  save(gameId: string, tokens: string[]): void {
    this.memory.set(gameId, [...tokens]);
    try {
      localStorage.setItem(PREFIX + gameId, JSON.stringify(tokens));
    } catch {
      // Speicher nicht verfügbar: nur im Arbeitsspeicher halten
    }
  }

  load(gameId: string): string[] {
    const cached = this.memory.get(gameId);
    if (cached) {
      return [...cached];
    }
    try {
      const raw = localStorage.getItem(PREFIX + gameId);
      const parsed: unknown = raw ? JSON.parse(raw) : [];
      return Array.isArray(parsed) ? parsed.filter((t): t is string => typeof t === 'string') : [];
    } catch {
      return [];
    }
  }

  /** Zuletzt angelegte Partie (für „Fortsetzen“ nach einem Neuladen). */
  lastGameId(): string | null {
    try {
      return localStorage.getItem(LAST_GAME);
    } catch {
      return null;
    }
  }

  rememberLast(gameId: string): void {
    try {
      localStorage.setItem(LAST_GAME, gameId);
    } catch {
      // ignorieren
    }
  }
}
