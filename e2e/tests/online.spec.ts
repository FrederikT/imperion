import { Page, expect, test } from '@playwright/test';
import { checkPage } from './a11y';

/**
 * M4 (Schritt 11.2): zwei Geräte (getrennte Browserkontexte, also getrennter localStorage) treffen sich in einer Lobby
 * und spielen dieselbe Partie. Jedes Gerät hält nur seinen Sitz: kein Übergabedialog, und nur das Gerät am Zug kann
 * setzen.
 */
const SEED = 20261130;

const version = async (page: Page) =>
  Number(await page.locator('main.game').getAttribute('data-version'));

test('Zwei Geräte über eine Lobby in derselben Partie', async ({ browser }) => {
  const annaContext = await browser.newContext();
  const benContext = await browser.newContext();
  const anna = await annaContext.newPage();
  const ben = await benContext.newPage();

  try {
    // Anna legt eine Lobby an
    await anna.goto(`/online?seed=${SEED}`);
    await anna.getByLabel('Dein Name').fill('Anna');
    await anna.getByRole('button', { name: 'Lobby anlegen' }).click();
    await expect(anna).toHaveURL(/\/lobby\/[0-9a-f-]{36}\?seed=/);
    const code = (await anna.locator('.code-value').textContent())!.trim();
    // Zug-Timer als Lobby-Option (F-60)
    await anna.getByLabel('Zeit pro Zug').selectOption('2');
    expect(code).toMatch(/^[A-Z2-9]{6}$/);

    // Ben tritt per Code bei (Kleinschreibung genügt)
    await ben.goto('/online');
    await ben.getByLabel('Dein Name').fill('Ben');
    await ben.getByLabel('Einladungscode').fill(code.toLowerCase());
    await ben.getByRole('button', { name: 'Beitreten', exact: true }).click();
    await expect(ben).toHaveURL(/\/lobby\//);
    await expect(anna.locator('.lobby-seat')).toHaveCount(2);

    // Chat in der Lobby (F-10)
    await ben.getByLabel('Nachricht').fill('Hallo Anna');
    await ben.getByRole('button', { name: 'Senden' }).click();
    await expect(anna.getByRole('log')).toContainText('Ben: Hallo Anna');

    // Barrierefreiheit der Lobby (F-57): Gastgeber- und Gastsicht
    await checkPage(anna);
    await checkPage(ben);

    // Start erst, wenn Ben bereit ist
    const start = anna.getByRole('button', { name: 'Partie starten' });
    await expect(start).toBeDisabled();
    await ben.getByRole('button', { name: 'Bereit', exact: true }).click();
    await expect(anna.locator('.lobby-seat').nth(1).locator('.seat-state')).toHaveText('bereit');
    await expect(start).toBeEnabled();
    await start.click();

    // Beide landen in derselben Partie, ohne Übergabedialog
    await expect(anna).toHaveURL(/\/game\/[0-9a-f-]{36}$/);
    await expect(ben).toHaveURL(anna.url());
    for (const page of [anna, ben]) {
      await expect(page.locator('[data-territory]')).toHaveCount(42);
      await expect(page.getByRole('dialog', { name: /Übergabe/ })).toHaveCount(0);
    }

    // Restzeit des Zugs auf beiden Geräten (Server meldet sie beim Anbinden und bei jedem neuen Zug)
    for (const page of [anna, ben]) {
      await expect(page.locator('.turn-timer')).toContainText(/[0-2]:\d\d/);
    }

    // Nur das Gerät am Zug kann setzen; das andere wartet und sieht danach die neue Version
    const current = (await anna.locator('header .current .p-name').textContent())!.trim();
    const [active, waiting] = current === 'Anna' ? [anna, ben] : [ben, anna];
    await expect(waiting.locator('app-play-panel')).toContainText('Warte auf den Zug');
    const own = active.locator(`[data-territory][aria-label*="${current} ("]`).first();
    await own.focus();
    await active.keyboard.press('Enter');
    const before = await version(waiting);
    await active.getByRole('button', { name: 'Hier setzen', exact: true }).click();
    await expect.poll(() => version(waiting)).toBeGreaterThan(before);
    await expect(waiting.locator('.log')).toContainText(`${current} setzt 1 auf`);

    // Chat in der Partie: nur online sichtbar, erreicht das andere Gerät
    await anna.getByLabel('Nachricht').fill('Viel Glück');
    await anna.getByRole('button', { name: 'Senden' }).click();
    await expect(ben.getByRole('log')).toContainText('Anna: Viel Glück');
  } finally {
    await annaContext.close();
    await benContext.close();
  }
});
