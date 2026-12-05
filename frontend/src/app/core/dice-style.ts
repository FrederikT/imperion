import { playerPattern } from '../map/world-map';
import { onColor, playerColor } from './theme';

/**
 * Würfelstil je Sitz (F-67): Muster und Flächenfarbe als `"<muster> #rrggbb"`, geprüft vom Server (`DiceStyle.cs`).
 * `null` heißt Standard: Spielerfarbe mit dem Muster des Sitzes auf der Karte.
 */
export const DICE_PATTERNS = [
  ['solid', 'Einfarbig'],
  ['stripes', 'Streifen'],
  ['dots', 'Punkte'],
  ['cross', 'Kreuze'],
  ['grid', 'Gitter'],
  ['wave', 'Wellen'],
  ['marble', 'Marmor'],
  ['metal', 'Metall'],
] as const;
export type DicePattern = (typeof DICE_PATTERNS)[number][0];

export const DICE_COLORS = [
  ['#f4efe4', 'Elfenbein'],
  ['#e3b62e', 'Gold'],
  ['#d9822b', 'Orange'],
  ['#c2463b', 'Rot'],
  ['#7a1f2b', 'Weinrot'],
  ['#d77fb2', 'Rosa'],
  ['#6b4c9a', 'Violett'],
  ['#2e6fb0', 'Blau'],
  ['#1f8a8a', 'Türkis'],
  ['#5f9a4b', 'Grün'],
  ['#8b5a2b', 'Braun'],
  ['#8e959b', 'Silber'],
  ['#2a2f36', 'Schwarz'],
] as const;

export interface DiceLook {
  pattern: DicePattern;
  face: string;
  pip: string;
}

const STYLE = /^(solid|stripes|dots|cross|grid|wave|marble|metal) (#[0-9a-f]{6})$/;

/** Muster der Karte (`playerPattern`, E-44) als Würfelmuster; `p-none` wird einfarbig. */
const fromMap = (seat: number, mapPattern?: string | null): DicePattern => {
  const p = playerPattern(seat, mapPattern).slice(2);
  return p === 'none' ? 'solid' : (p as DicePattern);
};

/** Aussehen der Würfel eines Sitzes; ungültige oder fehlende Angaben ergeben den Standard. */
export function diceLook(
  style: string | null | undefined,
  seat: number,
  colorId: number,
  mapPattern?: string | null,
): DiceLook {
  const m = style ? STYLE.exec(style) : null;
  const face = m ? m[2] : playerColor(colorId).toLowerCase();
  return {
    pattern: m ? (m[1] as DicePattern) : fromMap(seat, mapPattern),
    face,
    pip: onColor(face),
  };
}

export const diceStyle = (pattern: DicePattern, face: string) => `${pattern} ${face}`;
