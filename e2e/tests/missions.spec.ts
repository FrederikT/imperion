import { expect, test } from '@playwright/test';
import { MapLogic, playToEnd } from './bot';

/**
 * M2 (Schritt 8.4): Partie mit allen wählbaren Optionen (Missionen, feste Tauschwerte, Joker). Die Optionen werden im
 * Setup gewählt; die Startaufstellung spielt der Bot über den Hub. Geprüft wird im Browser, dass die eigene Mission erst
 * nach der Übergabe erscheint (GR-S-09) und bei Spielende alle Missionen aufgedeckt sind (GR-S-10).
 */
const SEED = 20261115;

test('Missionspartie mit festen Tauschwerten und Jokern', async ({ page, request, baseURL }) => {
  const map = (await (await request.get('/api/maps/classic')).json()).logic as MapLogic;

  await page.goto(`/new?seed=${SEED}`);
  await page.getByLabel('Siegbedingung').selectOption('missions');
  await page.getByLabel('Kartenwerte').selectOption('fixed');
  await page.getByLabel('Joker').selectOption('classic');
  await page.getByRole('button', { name: 'Partie starten' }).click();
  await expect(page).toHaveURL(/\/game\/[0-9a-f-]{36}$/);
  const gameId = page.url().split('/').pop()!;
  await expect(page.locator('[data-territory]')).toHaveCount(42);

  // Während der Startaufstellung keine Mission sichtbar (Zug 0, keine Übergabe)
  await expect(page.locator('.mission')).toHaveCount(0);

  const tokens = await page.evaluate(
    (id) => JSON.parse(localStorage.getItem(`conquer.tokens.${id}`) ?? '[]') as string[],
    gameId,
  );
  expect(tokens).toHaveLength(3);

  // Startaufstellung per Bot, bis Zug 1 beginnt
  const { view } = await playToEnd(baseURL!, gameId, tokens, map, 1_000, (v) => v.turn >= 1);
  expect(view.phase).toBe('reinforce');

  // Übergabe: Mission und Karten verdeckt, danach die eigene Mission
  const dialog = page.getByRole('dialog', { name: /Übergabe/ });
  await expect(dialog).toContainText('Karten und Mission');
  await expect(page.locator('.mission')).toHaveCount(0);
  await page.keyboard.press('Enter');
  await expect(dialog).toHaveCount(0);
  await expect(page.locator('.mission')).toContainText('Deine geheime Mission');
  await expect(page.locator('.mission p')).not.toBeEmpty();

  // Rest der Partie per Bot; der Browser zeigt den Sieger und alle Missionen
  const end = await playToEnd(baseURL!, gameId, tokens, map);
  expect(end.view.winner).not.toBeNull();
  test.info().annotations.push({ type: 'bot', description: `Ende in Zug ${end.view.turn}` });

  const gameover = page.locator('section.gameover');
  await expect(gameover).toContainText('gewinnt die Partie!', { timeout: 30_000 });
  await expect(gameover.locator('.missions li')).toHaveCount(3);
  await expect(page.locator('.mission')).toHaveCount(0);
  await expect(page.getByRole('dialog', { name: /Übergabe/ })).toHaveCount(0);
  await expect(page.locator('.log')).toContainText('Alle Missionen sind aufgedeckt.');
});
