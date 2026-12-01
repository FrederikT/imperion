import { existsSync, readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { ColorsJson, MapData, MapJson } from '../app/core/map-data';
import { PlayerSummary, PlayerView, TerritoryView } from '../app/core/protocol';

/** Sucht `data/` vom Arbeitsverzeichnis aufwärts (Tests laufen aus `frontend/` oder dem Repo-Wurzelverzeichnis). */
function findDataDir(): string {
  let dir = process.cwd();
  for (let i = 0; i < 5; i++) {
    if (existsSync(join(dir, 'data', 'maps', 'classic', 'map.json'))) {
      return join(dir, 'data');
    }
    dir = dirname(dir);
  }
  throw new Error('data/ nicht gefunden');
}

const root = findDataDir();

/** Echte Kartendaten aus `data/` (Klassik-Karte und -Farben). */
export const mapJson = JSON.parse(
  readFileSync(join(root, 'maps', 'classic', 'map.json'), 'utf-8'),
) as MapJson;
export const colorsJson = JSON.parse(
  readFileSync(join(root, 'themes', 'classic', 'colors.json'), 'utf-8'),
) as ColorsJson;
export const data = new MapData(mapJson, colorsJson);

export function player(id: number, name: string, colorId = id + 1): PlayerSummary {
  return {
    id,
    name,
    kind: 'human',
    colorId,
    eliminated: false,
    resigned: false,
    territories: 0,
    armies: 0,
    cards: 0,
    armiesToPlace: 0,
  };
}

/**
 * Ansicht für Tests: Südamerika gehört Spieler 0, alles andere Spieler 1, je 3 Einheiten; einzelne Länder lassen sich
 * über <paramref name="armies"/> und <paramref name="owners"/> überschreiben.
 */
export function makeView(
  overrides: Partial<PlayerView> = {},
  armies: Record<string, number> = {},
  owners: Record<string, number> = {},
): PlayerView {
  const territories: TerritoryView[] = mapJson.logic.territories.map((t) => ({
    id: t.id,
    owner: owners[t.id] ?? (t.continent === 'south-america' ? 0 : 1),
    armies: armies[t.id] ?? 3,
  }));
  return {
    gameId: 'g',
    version: 1,
    mapId: 'classic',
    viewer: 0,
    phase: 'reinforce',
    turn: 1,
    currentPlayer: 0,
    turnOrder: [0, 1],
    placementQuota: 3,
    players: [player(0, 'Anna'), player(1, 'Ben')],
    territories,
    occupation: null,
    conqueredThisTurn: false,
    winner: null,
    drawPileCount: 30,
    discardPileCount: 0,
    tradeCount: 0,
    nextTradeValue: 4,
    tradeBonusUsedThisTurn: false,
    hand: [],
    rules: {
      victory: 'worldDomination',
      cardValues: 'escalating',
      jokers: 'none',
      twoPlayer: 'noNeutral',
      fortify: 'connectedOnce',
    },
    mission: null,
    revealedMissions: [],
    ...overrides,
  };
}

/** Karten-IDs mit dem angegebenen Symbol, in Kartenreihenfolge. */
export const cardsWith = (symbol: 'infantry' | 'cavalry' | 'artillery') =>
  mapJson.logic.territories.filter((t) => t.card === symbol).map((t) => t.id);
