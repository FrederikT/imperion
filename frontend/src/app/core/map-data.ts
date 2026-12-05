import { Injectable } from '@angular/core';

/** Ausschnitt aus `data/maps/<id>/map.json` (MAP_DATA.md §2), soweit das Frontend ihn braucht. */
export interface MapJson {
  id: string;
  logic: {
    continents: { id: string; bonus: number }[];
    territories: { id: string; continent: string; card: 'infantry' | 'cavalry' | 'artillery' }[];
    edges: [string, string][];
    missions?: MissionJson[];
  };
  geometry: {
    derivedMapGroupTransform: { translate: [number, number]; scale: number };
    legacyRenderTransform: {
      canvas: [number, number];
      unitLabelSize: [number, number];
      seaRouteOffset: number;
    };
    territories: Record<
      string,
      {
        svgPath: string;
        labelPosition: [number, number];
        /** Ort im Land, falls die Marke wegen Platzmangel daneben steht (Hinweislinie). */
        labelAnchor?: [number, number];
      }
    >;
    seaRoutes: { from: string; to: string; points: [[number, number], [number, number]] }[];
  };
  i18n: { de: { continents: Record<string, string>; territories: Record<string, string> } };
}

/** Strukturierte Mission aus `map.json` (MAP_DATA §2). */
export type MissionJson =
  | { id: number; type: 'continents'; continents: string[]; plusAnyContinent: boolean }
  | { id: number; type: 'territories'; count: number; minArmiesEach: number }
  | {
      id: number;
      type: 'eliminateColor';
      colorId: number;
      fallback: { type: 'territories'; count: number; minArmiesEach: number };
    };

/** Symbol einer Karte; Joker gehören zu keinem Land (GR-K-06/GR-K-07). */
export type CardSymbol = 'infantry' | 'cavalry' | 'artillery' | 'joker';

/** Karten-IDs der Joker (Server: CardDeck.JokerIds). */
export const JOKER_IDS = ['joker-1', 'joker-2'];

export interface ThemeColor {
  id: number;
  key: string;
  hex: string;
}

export interface ColorsJson {
  colors: ThemeColor[];
  i18n: { de: Record<string, string> };
}

/** Aufbereitete Kartendaten für die Darstellung. */
export class MapData {
  readonly neighbors = new Map<string, string[]>();

  constructor(
    readonly map: MapJson,
    readonly colors: ColorsJson,
  ) {
    for (const t of map.logic.territories) {
      this.neighbors.set(t.id, []);
    }
    for (const [a, b] of map.logic.edges) {
      this.neighbors.get(a)?.push(b);
      this.neighbors.get(b)?.push(a);
    }
    for (const list of this.neighbors.values()) {
      list.sort();
    }
  }

  territoryName(id: string): string {
    return this.map.i18n.de.territories[id] ?? id;
  }

  continentName(id: string): string {
    return this.map.i18n.de.continents[id] ?? id;
  }

  color(colorId: number): ThemeColor | undefined {
    return this.colors.colors.find((c) => c.id === colorId);
  }

  colorName(colorId: number): string {
    const c = this.color(colorId);
    return c ? (this.colors.i18n.de[c.key] ?? c.key) : String(colorId);
  }

  card(id: string): CardSymbol | undefined {
    return JOKER_IDS.includes(id)
      ? 'joker'
      : this.map.logic.territories.find((t) => t.id === id)?.card;
  }

  mission(id: number): MissionJson | undefined {
    return this.map.logic.missions?.find((m) => m.id === id);
  }

  areAdjacent(a: string, b: string): boolean {
    return this.neighbors.get(a)?.includes(b) ?? false;
  }
}

/** Lädt Karte und Farbtheme vom Server (`/api/maps`, `/api/themes`). */
@Injectable({ providedIn: 'root' })
export class MapDataService {
  private readonly cache = new Map<string, Promise<MapData>>();

  /** Lädt eine Karte (ADR-0009); Fehlschläge bleiben nicht im Cache. */
  load(mapId = 'classic'): Promise<MapData> {
    let entry = this.cache.get(mapId);
    if (!entry) {
      entry = Promise.all([
        fetch(`/api/maps/${encodeURIComponent(mapId)}`).then((r) => this.json<MapJson>(r)),
        fetch('/api/themes/classic/colors').then((r) => this.json<ColorsJson>(r)),
      ]).then(([map, colors]) => new MapData(map, colors));
      entry.catch(() => this.cache.delete(mapId));
      this.cache.set(mapId, entry);
    }
    return entry;
  }

  private async json<T>(response: Response): Promise<T> {
    if (!response.ok) {
      throw new Error(`Kartendaten nicht verfügbar (${response.status})`);
    }
    return (await response.json()) as T;
  }
}
