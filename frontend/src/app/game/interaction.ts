import { MapData } from '../core/map-data';
import { GameAction, PlayerView } from '../core/protocol';

/**
 * Bedienhilfen für die Karte: welche Länder als Quelle bzw. Ziel hervorgehoben werden. Das sind **keine Regeln**:
 * Der Server prüft jede Aktion (ADR-0001); die Hilfen sparen nur offensichtlich ungültige Klicks.
 */
export interface Selection {
  source: string | null;
  target: string | null;
}

const owner = (view: PlayerView, id: string) => view.territories.find((t) => t.id === id)?.owner;
const armies = (view: PlayerView, id: string) =>
  view.territories.find((t) => t.id === id)?.armies ?? 0;

/** Eigene Länder, die über eine Kette eigener Länder von <paramref name="from"/> erreichbar sind (ohne Quelle). */
export function connectedOwn(view: PlayerView, data: MapData, from: string): string[] {
  const me = owner(view, from);
  const seen = new Set([from]);
  const queue = [from];
  while (queue.length > 0) {
    const current = queue.shift()!;
    for (const n of data.neighbors.get(current) ?? []) {
      if (!seen.has(n) && owner(view, n) === me) {
        seen.add(n);
        queue.push(n);
      }
    }
  }
  seen.delete(from);
  return [...seen].sort();
}

/** Länder, die in der aktuellen Phase hervorgehoben werden. */
export function highlightTargets(view: PlayerView, data: MapData, selection: Selection): string[] {
  const me = view.currentPlayer;
  switch (view.phase) {
    case 'initialPlacement':
    case 'reinforce':
    case 'forcedTrade':
      return view.territories.filter((t) => t.owner === me).map((t) => t.id);
    case 'attack':
      if (!selection.source) {
        return view.territories
          .filter(
            (t) =>
              t.owner === me &&
              t.armies >= 2 &&
              (data.neighbors.get(t.id) ?? []).some((n) => owner(view, n) !== me),
          )
          .map((t) => t.id);
      }
      return (data.neighbors.get(selection.source) ?? []).filter((n) => owner(view, n) !== me);
    case 'fortify':
      if (!selection.source) {
        return view.territories.filter((t) => t.owner === me && t.armies >= 2).map((t) => t.id);
      }
      // GR-B-01 je nach Option (E-3): verbundene Kette oder nur Nachbarländer
      return view.rules.fortify === 'adjacentOnce' || view.rules.fortify === 'unlimited'
        ? (data.neighbors.get(selection.source) ?? []).filter((n) => owner(view, n) === me).sort()
        : connectedOwn(view, data, selection.source);
    default:
      return [];
  }
}

/** Nächste Auswahl nach einem Klick auf ein Land; ein Klick auf die Quelle hebt die Auswahl auf. */
export function select(
  view: PlayerView,
  data: MapData,
  selection: Selection,
  id: string,
): Selection {
  if (selection.source === id) {
    return { source: null, target: null };
  }
  if (view.phase === 'attack' || view.phase === 'fortify') {
    if (selection.source && highlightTargets(view, data, selection).includes(id)) {
      return { source: selection.source, target: id };
    }
    return highlightTargets(view, data, { source: null, target: null }).includes(id)
      ? { source: id, target: null }
      : selection;
  }
  return owner(view, id) === view.currentPlayer ? { source: id, target: null } : selection;
}

/** Höchste Würfelzahl des Angreifers (Anzeige; der Server prüft GR-A-02). */
export const maxAttackDice = (view: PlayerView, source: string) =>
  Math.min(3, armies(view, source) - 1);

/** Höchstzahl für eine Bewegung (Anzeige; der Server prüft GR-B-02). */
export const maxMove = (view: PlayerView, source: string) => armies(view, source) - 1;

/**
 * Gültige Kartensätze (Anzeige; der Server prüft GR-K-01/GR-K-06): drei gleiche oder drei verschiedene Symbole;
 * mit mindestens einem Joker ist jede Kombination gültig.
 */
export function isValidSet(data: MapData, cards: string[]): boolean {
  if (cards.length !== 3) {
    return false;
  }
  const symbols = cards.map((c) => data.card(c));
  if (symbols.includes('joker')) {
    return true;
  }
  const distinct = new Set(symbols);
  return distinct.size === 1 || distinct.size === 3;
}

export function tradeAction(cards: string[]): GameAction {
  return { type: 'tradeCards', card1: cards[0], card2: cards[1], card3: cards[2] };
}
