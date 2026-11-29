import { GameEvent } from '../core/protocol';

/** Sichtbare Änderung auf einem Land (UI_ALTERNATIVEN §5): Zahl „+3“/„−2“, Treffer, Eroberung. */
export interface MapEffect {
  territoryId: string;
  /** Angezeigte Änderung der Einheiten; 0 = nur die Marke wächst kurz. */
  delta: number;
  /** Fläche blitzt auf (Verlust im Kampf). */
  hit: boolean;
  /** Fläche wechselt mit Eroberungsmarkierung die Farbe. */
  conquered: boolean;
}

/** Letzte Eroberung, deren Nachrücken noch aussteht (Nachrücken kommt in einer späteren Nachricht). */
export interface PendingConquest {
  from: string;
  to: string;
  minArmies: number;
}

const text = (event: GameEvent, key: string) => String(event[key]);
const num = (event: GameEvent, key: string) => Number(event[key]);

/**
 * Leitet die Effekte aus den Ereignissen einer `StateChangedMessage` ab, nicht aus einem Vergleich zweier Sichten.
 * `armiesMoved` beim Nachrücken trägt die Gesamtzahl im eroberten Land (Engine: `ArmiesMoved`); angezeigt wird nur
 * der Teil über der Mindestzahl, die mit `territoryConquered` schon nachgerückt ist. Deshalb merkt sich der Aufrufer
 * die offene Eroberung über Nachrichten hinweg.
 */
export function effectsFromEvents(
  events: readonly GameEvent[],
  pending: PendingConquest | null,
): { effects: MapEffect[]; pending: PendingConquest | null } {
  const effects: MapEffect[] = [];
  const add = (territoryId: string, delta: number, hit = false, conquered = false) =>
    effects.push({ territoryId, delta, hit, conquered });

  for (const event of events) {
    switch (event.type) {
      case 'armiesPlaced':
        add(text(event, 'territoryId'), num(event, 'count'));
        break;
      case 'tradeBonusPlaced':
        add(text(event, 'territoryId'), num(event, 'armies'));
        break;
      case 'diceRolled': {
        const attackerLosses = num(event, 'attackerLosses');
        const defenderLosses = num(event, 'defenderLosses');
        if (attackerLosses > 0) {
          add(text(event, 'from'), -attackerLosses, true);
        }
        if (defenderLosses > 0) {
          add(text(event, 'to'), -defenderLosses, true);
        }
        break;
      }
      case 'territoryConquered': {
        const from = text(event, 'from');
        const to = text(event, 'to');
        const minArmies = num(event, 'minArmies');
        add(to, minArmies, false, true);
        add(from, -minArmies);
        pending = { from, to, minArmies };
        break;
      }
      case 'armiesMoved': {
        const from = text(event, 'from');
        const to = text(event, 'to');
        const total = num(event, 'totalArmies');
        const moved =
          pending && pending.from === from && pending.to === to ? total - pending.minArmies : total;
        pending = null;
        if (moved > 0) {
          add(to, moved);
          add(from, -moved);
        }
        break;
      }
      case 'turnEnded':
      case 'turnStarted':
        pending = null;
        break;
    }
  }
  return { effects, pending };
}

/**
 * Kurslinie zwischen zwei Markenpositionen (UI_ALTERNATIVEN §6): leicht gebogen, beginnt außerhalb der Quellmarke und
 * endet vor der Zielmarke, damit die Pfeilspitze nicht verdeckt wird.
 */
export function arrowPath(from: readonly [number, number], to: readonly [number, number]): string {
  const [x1, y1] = from;
  const [x2, y2] = to;
  const len = Math.hypot(x2 - x1, y2 - y1) || 1;
  const ux = (x2 - x1) / len;
  const uy = (y2 - y1) / len;
  const mx = (x1 + x2) / 2 - uy * len * 0.18;
  const my = (y1 + y2) / 2 + ux * len * 0.18;
  const r = (n: number) => Math.round(n * 10) / 10;
  return `M${r(x1 + ux * 28)} ${r(y1 + uy * 28)}Q${r(mx)} ${r(my)} ${r(x2 - ux * 34)} ${r(y2 - uy * 34)}`;
}
