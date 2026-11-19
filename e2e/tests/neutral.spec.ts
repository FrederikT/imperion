import { expect, test } from '@playwright/test';

/** GR-G-07 (E-21): neutrale Armee bei 2 Spielern, im Setup wählbar. */
test('Zwei Spieler mit neutraler Armee', async ({ page }) => {
  await page.goto('/?seed=20261119');

  // Bei 3 Spielern gibt es die Auswahl nicht
  await expect(page.getByLabel('Neutrale Armee')).toHaveCount(0);
  await page
    .getByRole('button', { name: /^Entfernen/ })
    .last()
    .click();
  await page.getByLabel('Neutrale Armee').selectOption('neutralArmy');
  await page.getByRole('button', { name: 'Partie starten' }).click();
  await expect(page).toHaveURL(/\/game\/[0-9a-f-]{36}$/);

  const labels = page.locator('[data-territory]');
  await expect(labels).toHaveCount(42);
  const owners = await labels.evaluateAll((els) =>
    els.map((e) => e.getAttribute('aria-label')!.split(', ')[1]),
  );
  expect(owners.filter((o) => o === 'Neutral')).toHaveLength(14);
  expect(owners.filter((o) => o.startsWith('Spieler 1'))).toHaveLength(14);
  expect(owners.filter((o) => o.startsWith('Spieler 2'))).toHaveLength(14);
  await expect(page.locator('table.players')).toContainText('(neutrale Armee)');
  // Die Neutralen sind zu Beginn nicht am Zug (dass sie nie ziehen, prüfen die Engine-Tests)
  await expect(page.locator('header.status strong').nth(1)).not.toHaveText('Neutral');
});
