import { rmSync } from 'node:fs';

/** Räumt den Temp-Ordner des Laufs auf (SQLite-Datei); schlägt das fehl (z. B. Datei noch gesperrt), bleibt er liegen. */
export default function globalTeardown(): void {
  const dir = process.env['CONQUER_E2E_DIR'];
  if (dir) {
    try {
      rmSync(dir, { recursive: true, force: true });
    } catch {
      // nicht kritisch
    }
  }
}
