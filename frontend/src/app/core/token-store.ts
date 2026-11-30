import { Injectable } from '@angular/core';

const PREFIX = 'conquer.tokens.';
const LAST_GAME = 'conquer.lastGame';
const INDEX = 'conquer.games';

/** Eigene Partie auf diesem Gerät (F-37): ID, Zeitpunkt und eine Beschreibung (Namen der Sitze). */
export interface SavedGame {
  id: string;
  savedAt: string;
  label: string;
}

/** Höchstens so viele Partien merkt sich ein Gerät; ältere fallen aus der Liste (ihre Tokens auch). */
export const MAX_SAVED_GAMES = 20;

/**
 * Sitzungstokens je Partie im localStorage (MULTIPLAYER §1). Fehler beim Zugriff (privater Modus, Sperre)
 * werden geschluckt; dann gilt die Partie nur für diese Sitzung.
 */
@Injectable({ providedIn: 'root' })
export class TokenStore {
  private readonly memory = new Map<string, string[]>();

  save(gameId: string, tokens: string[], label = ''): void {
    this.memory.set(gameId, [...tokens]);
    try {
      localStorage.setItem(PREFIX + gameId, JSON.stringify(tokens));
      const others = this.games().filter((g) => g.id !== gameId);
      const index = [{ id: gameId, savedAt: new Date().toISOString(), label }, ...others];
      for (const dropped of index.slice(MAX_SAVED_GAMES)) {
        localStorage.removeItem(PREFIX + dropped.id);
      }
      localStorage.setItem(INDEX, JSON.stringify(index.slice(0, MAX_SAVED_GAMES)));
    } catch {
      // Speicher nicht verfügbar: nur im Arbeitsspeicher halten
    }
  }

  /** Eigene Partien auf diesem Gerät, neueste zuerst (nur solche, deren Tokens noch vorhanden sind). */
  games(): SavedGame[] {
    try {
      const parsed: unknown = JSON.parse(localStorage.getItem(INDEX) ?? '[]');
      const listed = Array.isArray(parsed)
        ? parsed.filter(
            (g): g is SavedGame =>
              !!g &&
              typeof g.id === 'string' &&
              typeof g.savedAt === 'string' &&
              !Number.isNaN(Date.parse(g.savedAt)) &&
              typeof g.label === 'string' &&
              localStorage.getItem(PREFIX + g.id) !== null,
          )
        : [];
      // Tokens aus der Zeit vor dem Index (Review #52): ohne Beschreibung und Zeitpunkt hinten anfügen
      const known = new Set(listed.map((g) => g.id));
      for (let i = 0; i < localStorage.length; i++) {
        const key = localStorage.key(i);
        const id = key?.startsWith(PREFIX) ? key.slice(PREFIX.length) : null;
        if (id && !known.has(id)) {
          known.add(id);
          listed.push({ id, savedAt: '', label: '' });
        }
      }
      return listed;
    } catch {
      return [];
    }
  }

  /** Partie auf diesem Gerät vergessen (Tokens und Listeneintrag). */
  forget(gameId: string): void {
    this.memory.delete(gameId);
    try {
      localStorage.removeItem(PREFIX + gameId);
      localStorage.setItem(INDEX, JSON.stringify(this.games().filter((g) => g.id !== gameId)));
      if (localStorage.getItem(LAST_GAME) === gameId) {
        localStorage.removeItem(LAST_GAME);
      }
    } catch {
      // ignorieren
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
