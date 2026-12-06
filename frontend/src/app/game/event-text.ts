import { MapData } from '../core/map-data';
import { GameEvent, PlayerSummary } from '../core/protocol';

export const CARD_NAMES: Record<string, string> = {
  infantry: 'Infanterie',
  cavalry: 'Kavallerie',
  artillery: 'Artillerie',
};

/** Kartenname mit Symbol, z. B. „Alaska (Infanterie)“. */
export function cardLabel(data: MapData, cardId: string): string {
  const symbol = data.card(cardId);
  if (symbol === 'joker') {
    return 'Joker';
  }
  return `${data.territoryName(cardId)} (${symbol ? CARD_NAMES[symbol] : '?'})`;
}

/**
 * Deutscher Protokolltext zu einem Ereignis (Ereignisprotokoll F-59, Live-Region). Unbekannte Ereignisse liefern
 * <c>null</c> und werden nicht angezeigt.
 */
export function describeEvent(
  event: GameEvent,
  players: PlayerSummary[],
  data: MapData,
): string | null {
  const name = (id: unknown) => players.find((p) => p.id === id)?.name ?? `Spieler ${String(id)}`;
  const land = (id: unknown) => data.territoryName(String(id));
  const num = (key: string) => Number(event[key]);
  switch (event.type) {
    case 'turnStarted':
      return `Zug ${num('turn')}: ${name(event['playerId'])} ist am Zug.`;
    case 'reinforcementsGranted':
      return `${name(event['playerId'])} erhält ${num('total')} Verstärkung.`;
    case 'armiesPlaced':
      return `${name(event['playerId'])} setzt ${num('count')} auf ${land(event['territoryId'])}.`;
    case 'diceRolled': {
      const a = (event['attackerDice'] as number[]).join('-');
      const d = (event['defenderDice'] as number[]).join('-');
      return (
        `${name(event['attackerId'])} greift ${land(event['to'])} (${name(event['defenderId'])}) von ${land(event['from'])} an: ${a} gegen ${d}. ` +
        `Verluste: Angreifer ${num('attackerLosses')}, Verteidiger ${num('defenderLosses')}.`
      );
    }
    case 'defenseRequested':
      return `${name(event['attackerId'])} greift ${land(event['to'])} von ${land(event['from'])} mit ${num('attackerDice')} ${num('attackerDice') === 1 ? 'Würfel' : 'Würfeln'} an; ${name(event['defenderId'])} wählt die Verteidigung.`;
    case 'territoryConquered':
      return `${name(event['attackerId'])} erobert ${land(event['to'])}.`;
    case 'armiesMoved':
      return `${name(event['playerId'])} zieht ${num('totalArmies')} nach ${land(event['to'])}.`;
    case 'playerEliminated':
      return `${name(event['playerId'])} ist ausgeschieden.`;
    case 'turnTimedOut':
      return `Die Zeit von ${name(event['playerId'])} ist abgelaufen; der Zug ist beendet.`;
    case 'gamePaused':
      return `${name(event['requestedBy'])} hat eine Pause bis ${new Date(String(event['until'])).toLocaleTimeString('de-DE', { hour: '2-digit', minute: '2-digit' })} Uhr eingelegt.`;
    case 'resumeVoted':
      return `${name(event['playerId'])} will weiterspielen.`;
    case 'gameResumed':
      return 'Die Pause ist vorbei, es geht weiter.';
    case 'turnForceEnded':
      return `${name(event['playerId'])} kommt nicht weiter: Zug beendet (${num('stalledTurns')}. Mal in Folge).`;
    case 'playerResigned':
      return `${name(event['playerId'])} gibt auf; die Armeen bleiben stehen.`;
    case 'gameWon':
      return `${name(event['playerId'])} gewinnt die Partie!`;
    case 'cardsTraded':
      return `${name(event['playerId'])} tauscht Karten gegen ${num('armies')} Einheiten.`;
    case 'tradeBonusPlaced':
      return `Bonus: +${num('armies')} auf ${land(event['territoryId'])}.`;
    case 'cardDrawn':
      return `${name(event['playerId'])} zieht eine Karte: ${cardLabel(data, String(event['cardId']))}.`;
    case 'cardDrawnRedacted':
      return `${name(event['playerId'])} zieht eine Karte.`;
    case 'cardsTransferred':
    case 'cardsTransferredRedacted':
      return `${name(event['toPlayer'])} übernimmt die Karten von ${name(event['fromPlayer'])}.`;
    case 'deckReshuffled':
      return 'Der Ablagestapel wird gemischt.';
    case 'missionsRevealed':
      return 'Alle Missionen sind aufgedeckt.';
    case 'missionChanged':
      return 'Deine Mission hat sich geändert: Es gilt jetzt der Ersatzauftrag.';
    case 'turnEnded':
      return `${name(event['playerId'])} beendet den Zug.`;
    default:
      return null;
  }
}
