/**
 * Spielerfarben der Gestaltung „Seekarte“ (E-22, docs/design/UI_ALTERNATIVEN.md §3.4). Die Farb-IDs und -namen kommen
 * weiter aus `data/themes/classic/colors.json`; nur der dargestellte Farbwert ist auf das Kartenpapier abgestimmt.
 * Die Datei ist generiert und wird deshalb nicht geändert.
 */
export const SEEKARTE_COLORS: Readonly<Record<number, string>> = {
  1: '#E3B62E', // gelb
  2: '#C2463B', // rot
  3: '#5F9A4B', // grün
  4: '#2E6FB0', // blau
  5: '#2A2F36', // schwarz
  6: '#D77FB2', // rosa
};

/** Grau für die neutrale Armee und Länder ohne Besitzer (GR-G-07), außerhalb der Spielerpalette. */
export const NEUTRAL_HEX = '#A3ABB0';

/** Dargestellter Farbwert zu einer Farb-ID; unbekannte IDs (auch die Neutralen, ID 0) werden grau. */
export const playerColor = (colorId: number | undefined): string =>
  (colorId !== undefined ? SEEKARTE_COLORS[colorId] : undefined) ?? NEUTRAL_HEX;

/** Relative Leuchtdichte einer Farbe `#RRGGBB` nach WCAG 2.2. */
export function luminance(hex: string): number {
  const channel = (i: number) => {
    const c = parseInt(hex.slice(i, i + 2), 16) / 255;
    return c <= 0.04045 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4;
  };
  return 0.2126 * channel(1) + 0.7152 * channel(3) + 0.0722 * channel(5);
}

/** Kontrastverhältnis zweier Farben nach WCAG 2.2 (1 … 21). */
export function contrast(a: string, b: string): number {
  const [hi, lo] = [luminance(a), luminance(b)].sort((x, y) => y - x);
  return (hi + 0.05) / (lo + 0.05);
}

const INK = '#172B3A';

/**
 * Schriftfarbe auf einer Spielerfarbe (`--on-c`): Tusche, wenn sie mindestens 4,5:1 erreicht (UI_ALTERNATIVEN §3.8),
 * sonst Weiß oder Schwarz, je nachdem, was stärker kontrastiert (Review #41: Grün erreicht mit Tusche nur 4,3:1).
 */
export function onColor(hex: string): string {
  if (contrast(INK, hex) >= 4.5) {
    return INK;
  }
  return contrast('#FFFFFF', hex) >= contrast('#000000', hex) ? '#FFFFFF' : '#000000';
}
