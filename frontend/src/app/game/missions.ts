import { MapData } from '../core/map-data';
import { MissionAssignment } from '../core/protocol';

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
    case 'eliminateColor':
      return assignment.fallback
        ? `${territoriesText(mission.fallback.count, mission.fallback.minArmiesEach)} (Ersatzauftrag: Die Farbe ${data.colorName(mission.colorId)} ist nicht im Spiel, ist deine eigene oder wurde von jemand anderem besiegt.)`
        : `Besiege alle Armeen der Farbe ${data.colorName(mission.colorId)}.`;
  }
}

function territoriesText(count: number, minArmies: number): string {
  return minArmies > 1
    ? `Besitze ${count} Länder mit jeweils mindestens ${minArmies} Einheiten.`
    : `Besitze ${count} Länder.`;
}
