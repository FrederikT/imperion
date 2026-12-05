import { expect, test } from '@playwright/test';
import { axeViolations, checkPage, contrast, unnamed } from './a11y';

/**
 * Barrierefreiheit (F-57, Schritt 13.4): je Seite eine h1 und ein `main`, alle Bedienelemente und Bilder mit
 * zugänglichem Namen, Textkontrast nach WCAG 2.2 AA, Bedienung per Tastatur. Dialoge der Partie (Übergabe, Kampf, Ergebnis)
 * prüft hotseat.spec, die Lobby online.spec.
 */

for (const [path, heading] of [
  ['/', 'Imperion'],
  ['/new', 'Imperion'],
  ['/online', 'Online spielen'],
  ['/rules', 'Spielregeln'],
  ['/settings', 'Einstellungen'],
  ['/credits', 'Credits'],
] as const) {
  test(`Barrierefreiheit: ${path}`, async ({ page }) => {
    await page.goto(path);
    await expect(page.locator('h1')).toContainText(heading);
    await checkPage(page);
  });
}

test('Barrierefreiheit: Partie und Karte per Tastatur', async ({ page }) => {
  await page.goto('/new?seed=20261130');
  await page.getByRole('button', { name: 'Partie starten' }).click();
  await expect(page).toHaveURL(/\/game\/[0-9a-f-]{36}$/);
  await expect(page.locator('[data-territory]')).toHaveCount(42);
  // E-45: Mit mehreren Menschen und Missionen zeigt schon die Startaufstellung die Übergabe (Mission je Sitz)
  await page.getByRole('button', { name: /^Ich bin / }).click();
  await checkPage(page);

  // Karte per Tastatur: ein Tab-Stopp, Pfeiltasten wechseln das Land
  const map = page.locator('[data-territory]:focus');
  await page.locator('[data-territory][tabindex="0"]').focus();
  await expect(map).toHaveCount(1);
  const first = await map.getAttribute('data-territory');
  await page.keyboard.press('ArrowRight');
  await expect(map).toHaveCount(1);
  expect(await map.getAttribute('data-territory')).not.toBe(first);
});

test('Barrierefreiheit: Titel per Tastatur bedienbar', async ({ page }) => {
  await page.goto('/');
  // Erst tabben, wenn das Menü gerendert ist (sonst landen frühe Tabs im Leeren; Flake auf main nach #73)
  await expect(page.getByRole('link', { name: 'Credits' })).toBeVisible();
  const reached: string[] = [];
  for (let i = 0; i < 8; i++) {
    await page.keyboard.press('Tab');
    reached.push(
      (await page.evaluate(() => document.activeElement?.textContent?.trim() ?? '')) || '',
    );
  }
  for (const name of ['Neue Partie an diesem Gerät', 'Online spielen', 'Spielregeln', 'Credits']) {
    expect(
      reached.some((r) => r.includes(name)),
      name,
    ).toBe(true);
  }
  await page.getByRole('link', { name: 'Spielregeln' }).focus();
  await page.keyboard.press('Enter');
  await expect(page).toHaveURL(/\/rules$/);
});

test('Die Prüfungen erkennen Verstöße', async ({ page }) => {
  await page.goto('/credits');
  await page.evaluate(() => {
    const low = document.createElement('p');
    low.textContent = 'Kaum lesbar';
    low.style.color = '#bbbbbb';
    low.style.background = '#ffffff';
    const button = document.createElement('button');
    button.type = 'button';
    document.querySelector('main')!.append(low, button);
  });
  expect(await unnamed(page)).toEqual(['button <button>']);
  expect((await contrast(page)).problems.join()).toContain('Kaum lesbar');
  const axe = (await axeViolations(page)).join();
  expect(axe).toContain('button-name');
  expect(axe).toContain('color-contrast');
});
