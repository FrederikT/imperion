import { Page, expect, test } from '@playwright/test';

/**
 * M3 (Schritt 9.3): ein Mensch gegen zwei KI-Sitze. Die KI-Sitze spielt der Server (E-17); im Browser gibt es für sie
 * keine Aktionen und keinen Übergabebildschirm (nur ein Mensch am Gerät). Pause der KI im E2E-Server 0 (E-18).
 */
const SEED = 20261116;

const phase = async (page: Page) =>
  (await page.locator('header .phase-name strong').textContent())!.trim();
const current = async (page: Page) =>
  (await page.locator('header .current .p-name').textContent())!.trim();

/** Verteidigt bei einem KI-Angriff mit 2 Würfeln (E-50: auch am gemeinsamen Gerät wählt der Mensch). */
async function defendIfAttacked(page: Page): Promise<void> {
  const dialog = page.getByRole('alertdialog', { name: 'Du wirst angegriffen' });
  if (await dialog.isVisible()) {
    await dialog
      .getByRole('button', { name: /^Mit [12] Würfel/ })
      .last()
      .click()
      .catch(() => undefined); // Dialog kann zwischen Prüfung und Klick verschwinden
  }
}

/** Wartet, bis der Mensch (Spieler 1) am Zug ist; verteidigt unterwegs. */
async function humanTurn(page: Page): Promise<void> {
  await expect
    .poll(
      async () => {
        await defendIfAttacked(page);
        return current(page);
      },
      { timeout: 60_000 },
    )
    .toBe('Spieler 1');
}

test('Ein Mensch gegen zwei KI-Sitze', async ({ page }) => {
  await page.goto(`/new?seed=${SEED}`);
  await page.getByLabel('Art von Spieler 2').selectOption('ai');
  await page.getByLabel('Art von Spieler 3').selectOption('ai');
  await page.getByRole('button', { name: 'Partie starten' }).click();
  await expect(page).toHaveURL(/\/game\/[0-9a-f-]{36}$/);
  await expect(page.locator('[data-territory]')).toHaveCount(42);

  // Startaufstellung: Der Mensch setzt über die Oberfläche, die KI-Sitze setzen von selbst
  let placements = 0;
  while ((await phase(page)) === 'Startaufstellung') {
    await humanTurn(page);
    if ((await phase(page)) !== 'Startaufstellung') {
      break;
    }

    const own = await page
      .locator('[data-territory]')
      .evaluateAll((els) =>
        els
          .find((e) => e.getAttribute('aria-label')!.includes(', Spieler 1 ('))!
          .getAttribute('data-territory')!,
      );
    await page.locator(`[data-territory="${own}"]`).focus();
    await page.keyboard.press('Enter');
    await expect(page.locator(`[data-territory="${own}"]`)).toHaveAttribute('aria-pressed', 'true');
    const before = Number(await page.locator('main.game').getAttribute('data-version'));
    await page.getByRole('button', { name: 'Hier setzen', exact: true }).click();
    await expect
      .poll(async () => Number(await page.locator('main.game').getAttribute('data-version')))
      .toBeGreaterThan(before);
    placements++;
    expect(placements).toBeLessThan(40);
  }

  // 3 Spieler, 35 Einheiten, 14 Länder: 21 eigene Setzaktionen des Menschen
  expect(placements).toBe(21);

  // Erster eigener Zug: keine Übergabe (nur ein Mensch), Verstärken, Angriff beenden, Zug beenden
  await humanTurn(page);
  await expect(page.getByRole('dialog', { name: /Übergabe/ })).toHaveCount(0);
  await expect.poll(() => phase(page)).toBe('Verstärken');
  const own = await page
    .locator('[data-territory]')
    .evaluateAll((els) =>
      els
        .find((e) => e.getAttribute('aria-label')!.includes(', Spieler 1 ('))!
        .getAttribute('data-territory')!,
    );
  await page.locator(`[data-territory="${own}"]`).focus();
  await page.keyboard.press('Enter');
  await page.getByRole('button', { name: 'Setzen', exact: true }).click();
  await expect.poll(() => phase(page)).toBe('Angreifen');
  const turn = Number((await page.locator('header .turn').textContent())!.replace(/\D/g, ''));
  await page.getByRole('button', { name: 'Angriff beenden', exact: true }).click();
  await expect.poll(() => phase(page)).toBe('Bewegen');
  await page.getByRole('button', { name: 'Zug beenden', exact: true }).click();

  // Die KI-Sitze ziehen von selbst; danach ist der Mensch im nächsten Zug wieder dran
  await expect
    .poll(
      async () => {
        await defendIfAttacked(page);
        return Number((await page.locator('header .turn').textContent())!.replace(/\D/g, ''));
      },
      { timeout: 60_000 },
    )
    .toBeGreaterThan(turn);
  await humanTurn(page);
  // Das Protokoll zeigt die letzten 15 Einträge; darin stehen Züge der KI-Sitze
  await expect(page.locator('.log')).toContainText(
    /Spieler [23] (greift|setzt|beendet|zieht|erhält)/,
  );
  await expect(page.locator('table.players')).toContainText('(KI)');
});
