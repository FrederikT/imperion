import { MapData } from '../core/map-data';
import { MissionAssignment, MissionGoal } from '../core/protocol';

/**
 * Deutscher Missionstext, erzeugt aus den strukturierten Daten in `map.json` (`logic.missions`). Die Legacy-Texte
 * werden bewusst nicht verwendet (E-9: vor einer Veröffentlichung neu zu formulieren).
 */
export function missionText(data: MapData, assignment: MissionAssignment): string {
  const mission = data.mission(assignment.missionId);
  if (!mission) {
    return `Mission ${assignment.missionId}`;
  }
  switch (mission.type) {
    case 'continents': {
      const names = mission.continents.map((c) => data.continentName(c));
      const list =
        names.length > 1 ? `${names.slice(0, -1).join(', ')} und ${names.at(-1)}` : names[0];
      return mission.plusAnyContinent
        ? `Erobere ${list} sowie einen weiteren Kontinent deiner Wahl.`
        : `Erobere ${list}.`;
    }
    case 'territories':
      return territoriesText(mission.count, mission.minArmiesEach);
    case 'eliminateColor': {
      const color = capitalize(data.colorName(mission.colorId));
      // Neutral formuliert, weil der Text bei Spielende auch für andere aufgedeckt wird (GR-S-10)
      return assignment.fallback
        ? `Ersatzauftrag: ${territoriesText(mission.fallback.count, mission.fallback.minArmiesEach)} (ursprünglich: Besiege alle Armeen der Farbe ${color}.)`
        : `Besiege alle Armeen der Farbe ${color}.`;
    }
  }
}

const capitalize = (text: string) => text.charAt(0).toUpperCase() + text.slice(1);

function territoriesText(count: number, minArmies: number): string {
  return minArmies > 1
    ? `Besitze ${count} Länder mit jeweils mindestens ${minArmies} Einheiten.`
    : `Besitze ${count} Länder.`;
}

/** Stand eines Teilziels als kurzer Text (F-68), z. B. „Europa: 5 von 7 Ländern“. */
export function goalText(data: MapData, goal: MissionGoal): string {
  const of = `${goal.have} von ${goal.need} ${goal.need === 1 ? 'Land' : 'Ländern'}`;
  switch (goal.kind) {
    case 'continent':
      return `${data.continentName(goal.continentId ?? '')}: ${of}`;
    case 'anyContinent':
      return `Weiterer Kontinent (am weitesten: ${data.continentName(goal.continentId ?? '')}): ${of}`;
    case 'territories':
      return `Länder: ${goal.have} von ${goal.need}`;
    case 'eliminate':
      return goal.have === 1
        ? 'Der Gegner hält noch 1 Land.'
        : `Der Gegner hält noch ${goal.have} Länder.`;
  }
}
