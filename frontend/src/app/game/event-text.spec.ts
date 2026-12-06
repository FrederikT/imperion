import { data, player } from '../../testing/map-fixture';
import { cardLabel, describeEvent } from './event-text';

const players = [player(0, 'Anna'), player(1, 'Ben')];
const text = (event: Record<string, unknown>) =>
  describeEvent(event as { type: string }, players, data);

describe('event-text', () => {
  it('describes turns, placements and reinforcements in German', () => {
    expect(text({ type: 'turnStarted', turn: 3, playerId: 1 })).toBe('Zug 3: Ben ist am Zug.');
    expect(text({ type: 'reinforcementsGranted', playerId: 0, total: 5 })).toBe(
      'Anna erhält 5 Verstärkung.',
    );
    expect(text({ type: 'armiesPlaced', playerId: 0, territoryId: 'brazil', count: 2 })).toBe(
      'Anna setzt 2 auf Brasilien.',
    );
  });

  it('describes a dice roll with both sides and losses', () => {
    expect(
      text({
        type: 'diceRolled',
        attackerId: 0,
        defenderId: 1,
        from: 'brazil',
        to: 'north-africa',
        attackerDice: [6, 4, 1],
        defenderDice: [5, 4],
        attackerLosses: 1,
        defenderLosses: 1,
      }),
    ).toBe(
      'Anna greift Nordafrika (Ben) von Brasilien an: 6-4-1 gegen 5-4. Verluste: Angreifer 1, Verteidiger 1.',
    );
  });

  it('shows card identities only when the event carries them', () => {
    expect(text({ type: 'cardDrawn', playerId: 0, cardId: 'alaska' })).toBe(
      `Anna zieht eine Karte: ${cardLabel(data, 'alaska')}.`,
    );
    expect(text({ type: 'cardDrawnRedacted', playerId: 1 })).toBe('Ben zieht eine Karte.');
    expect(cardLabel(data, 'alaska')).toBe('Alaska (Infanterie)');
  });

  it('falls back for unknown players and ignores unknown events', () => {
    expect(text({ type: 'playerEliminated', playerId: 7 })).toBe('Spieler 7 ist ausgeschieden.');
    expect(text({ type: 'resumeVoted', playerId: 7 })).toBe('Spieler 7 will weiterspielen.');
    expect(text({ type: 'gameResumed' })).toBe('Die Pause ist vorbei, es geht weiter.');
    expect(text({ type: 'turnTimedOut', playerId: 7, turn: 2 })).toBe(
      'Die Zeit von Spieler 7 ist abgelaufen; der Zug ist beendet.',
    );
    expect(text({ type: 'gamePaused', requestedBy: 7, until: '2026-12-01T14:30:00Z' })).toContain(
      'Pause bis',
    );
    expect(
      text({
        type: 'defenseRequested',
        attackerId: 7,
        defenderId: 8,
        from: 'x',
        to: 'y',
        attackerDice: 2,
      }),
    ).toContain('mit 2 Würfeln an; Spieler 8 wählt die Verteidigung.');
    expect(text({ type: 'turnForceEnded', playerId: 7, turn: 3, stalledTurns: 2 })).toBe(
      'Spieler 7 kommt nicht weiter: Zug beendet (2. Mal in Folge).',
    );
    expect(text({ type: 'playerResigned', playerId: 7 })).toBe(
      'Spieler 7 gibt auf; die Armeen bleiben stehen.',
    );
    expect(text({ type: 'gameWon', playerId: 1 })).toBe('Ben gewinnt die Partie!');
    expect(text({ type: 'somethingNew' })).toBeNull();
  });
});
