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
const database = join(mkdtempSync(join(tmpdir(), 'conquer-e2e-')), 'conquer.db');

export default defineConfig({
  testDir: './tests',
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
  webServer: {
    command: 'dotnet run --project ../backend/src/Conquer.Server --no-launch-profile',
    url: `${baseURL}/health`,
    timeout: 180_000,
    reuseExistingServer: false,
    stdout: 'ignore',
    stderr: 'pipe',
    env: {
      ASPNETCORE_URLS: baseURL,
      Conquer__WebRoot: resolve(__dirname, '../frontend/dist/frontend/browser'),
      Conquer__AllowFixedSeed: 'true',
      ConnectionStrings__Conquer: `Data Source=${database}`,
    },
  },
});
