import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { CardSymbol, MapData } from '../core/map-data';
import { PlayerView } from '../core/protocol';
import { CardIcon } from './card-icon';

export interface Inventory {
  title: string;
  /** Noch zu setzende Einheiten; nur in Setzphasen des eigenen Zuges. */
  quota: number | null;
  territories: number;
  armies: number;
  cardCounts: { symbol: CardSymbol; name: string; n: number }[];
  continents: {
    id: string;
    name: string;
    have: number;
    total: number;
    bonus: number;
    complete: boolean;
    share: number;
  }[];
}

const SYMBOLS: { symbol: CardSymbol; name: string }[] = [
  { symbol: 'infantry', name: 'Infanterie' },
  { symbol: 'cavalry', name: 'Kavallerie' },
  { symbol: 'artillery', name: 'Artillerie' },
  { symbol: 'joker', name: 'Joker' },
];

/**
 * Bestand des Sitzes am Zug: Länder und Einheiten aus der Sitzsicht (öffentlich), Kontinente aus den Kartendaten
 * (F-62). Kartensymbole nur, wenn das Gerät für diesen Sitz handelt (`mine`); sonst bleibt die Hand verborgen.
 */
export function inventoryOf(view: PlayerView, data: MapData, mine: boolean): Inventory | null {
  const p = view.players.find((x) => x.id === view.currentPlayer);
  if (!p || view.phase === 'gameOver') {
    return null;
  }
  const owned = new Set(view.territories.filter((t) => t.owner === p.id).map((t) => t.id));
  const continents = data.map.logic.continents.map((c) => {
    const ids = data.map.logic.territories.filter((t) => t.continent === c.id);
    const have = ids.filter((t) => owned.has(t.id)).length;
    return {
      id: c.id,
      name: data.continentName(c.id),
      have,
      total: ids.length,
      bonus: c.bonus,
      complete: have === ids.length,
      share: have / ids.length,
    };
  });
  const symbols = mine ? view.hand.map((id) => data.card(id)) : [];
  const placing = ['initialPlacement', 'reinforce', 'forcedTrade'].includes(view.phase);
  return {
    title: mine ? 'Dein Bestand' : `Bestand von ${p.name}`,
    quota: mine && placing ? view.placementQuota : null,
    territories: p.territories,
    armies: p.armies,
    cardCounts:
      symbols.length > 0
        ? SYMBOLS.map((s) => ({ ...s, n: symbols.filter((x) => x === s.symbol).length }))
        : [],
    continents,
  };
}

/** Linke Leiste: Bestand mit Zu-setzen-Zahl, Kartensymbolen und Kontinent-Übersicht (Seekarte, Schritt 10.3). */
@Component({
  selector: 'app-inventory-panel',
  imports: [CardIcon],
  templateUrl: './inventory-panel.html',
  styleUrl: './inventory-panel.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class InventoryPanel {
  readonly inventory = input.required<Inventory>();
  /** Kartensymbole zeigen (nicht während der Übergabe). */
  readonly showCards = input(true);
}
