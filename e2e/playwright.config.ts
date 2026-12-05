import { defineConfig, devices } from '@playwright/test';
import { mkdtempSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';

/**
 * E2E gegen den echten Server, der das gebaute Frontend selbst ausliefert (NF-13). Voraussetzung:
 * `npm --prefix ../frontend run build`. Jeder Lauf bekommt eine eigene SQLite-Datei; feste Seeds sind nur hier erlaubt.
 */
const port = Number(process.env['E2E_PORT'] ?? 5099);
const baseURL = `http://127.0.0.1:${port}`;
// Einmal je Lauf: die Konfiguration wird auch in jedem Worker geladen, die Umgebungsvariable erben sie.
process.env['CONQUER_E2E_DIR'] ??= mkdtempSync(join(tmpdir(), 'conquer-e2e-'));
/** Zweiter Server mit KI-Pause (E-18) für Prüfungen während eines KI-Zugs (Issue #36). */
export const slowAiPort = Number(process.env['E2E_SLOW_AI_PORT'] ?? port - 1);
const slowAiURL = `http://127.0.0.1:${slowAiPort}`;

/** Gemeinsame Einstellungen beider Server. */
const serverEnv = (url: string, file: string, aiDelayMs: number) => ({
  ASPNETCORE_URLS: url,
  Conquer__WebRoot: resolve(__dirname, '../frontend/dist/frontend/browser'),
  Conquer__AllowFixedSeed: 'true',
  // Der Bot sendet Tausende Aufrufe in Sekunden; die Begrenzung selbst prüfen die Servertests (Issue #19)
  Conquer__CallsPerSecond: '100000',
  Conquer__CreateGamesPerMinute: '1000',
  Conquer__ConnectionsPerMinute: '100000',
  Conquer__AiActionDelayMs: String(aiDelayMs),
  Conquer__AiBattleDelayMs: '0',
  Conquer__AiPlaceDelayMs: '0',
  ConnectionStrings__Conquer: `Data Source=${join(process.env['CONQUER_E2E_DIR']!, file)}`,
});

export default defineConfig({
  testDir: './tests',
  globalTeardown: './global-teardown.ts',
  timeout: 300_000,
  expect: { timeout: 10_000 },
  fullyParallel: false,
  workers: 1,
  retries: 0,
  forbidOnly: !!process.env['CI'],
  reporter: process.env['CI'] ? [['list'], ['html', { open: 'never' }]] : 'list',
  use: {
    baseURL,
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [
    {
      name: 'chromium',
      use: { ...devices['Desktop Chrome'], viewport: { width: 1400, height: 1000 } },
    },
  ],
  webServer: [
    {
      // Aus dem Projektordner starten (findet global.json); in der CI ist der Server schon gebaut
      command: `dotnet run --no-launch-profile${process.env['CI'] ? ' --no-build' : ''}`,
      cwd: resolve(__dirname, '../backend/src/Conquer.Server'),
      url: `${baseURL}/health`,
      timeout: 180_000,
      reuseExistingServer: false,
      stdout: 'ignore',
      stderr: 'pipe',
      env: serverEnv(baseURL, 'conquer.db', 0),
    },
    {
      // Startet nach dem ersten (Playwright startet die Server nacheinander), daher ohne eigenen Build
      command: 'dotnet run --no-launch-profile --no-build',
      cwd: resolve(__dirname, '../backend/src/Conquer.Server'),
      url: `${slowAiURL}/health`,
      timeout: 180_000,
      reuseExistingServer: false,
      stdout: 'ignore',
      stderr: 'pipe',
      env: serverEnv(slowAiURL, 'conquer-slow-ai.db', 500),
    },
  ],
});
