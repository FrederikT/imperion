import { Page, expect, test } from '@playwright/test';
import { slowAiPort } from '../playwright.config';
import { MapLogic, View, playToEnd } from './bot';

/**
 * Issue #36: Hotseat mit zwei Menschen und einer KI, gegen den zweiten E2E-Server mit KI-Pause (500 ms je Aktion,
 * E-18). Während die KI zieht, zeigt das Gerät weder Karten noch Mission eines Menschen und keinen Übergabedialog; die
 * Übergabe kommt erst beim nächsten Menschen. Die Züge der Menschen spielt der Bot über den Hub, der Browser zeigt sie.
 */
const SEED = 20261120;
/** Eine Eroberung je Zug genügt für eine Karte; mehr ließe den Bot früh eine Mission erfüllen (Spielende in Zug 3). */
const CALM = { maxConquestsPerTurn: 1 };
const slowAi = `http://127.0.0.1:${slowAiPort}`;
test.use({ baseURL: slowAi });

const current = async (page: Page) =>
  (await page.locator('header .current .p-name').textContent())!.trim();
const kindOf = (v: View, id: number) => v.players.find((p) => p.id === id)?.kind;
const successor = (v: View) =>
  v.turnOrder[(v.turnOrder.indexOf(v.currentPlayer) + 1) % v.turnOrder.length];

test('Zwei Menschen und eine KI am selben Gerät', async ({ page, request }) => {
  const map = (await (await request.get('/api/maps/classic')).json()).logic as MapLogic;

  await page.goto(`/new?seed=${SEED}`);
  await page.getByLabel('Siegbedingung').selectOption('missions');
  await page.getByLabel('Art von Spieler 3').selectOption('ai');
  await page.getByRole('button', { name: 'Partie starten' }).click();
  await expect(page).toHaveURL(/\/game\/[0-9a-f-]{36}$/);
  const gameId = page.url().split('/').pop()!;
  await expect(page.locator('[data-territory]')).toHaveCount(42);
  const tokens = await page.evaluate(
    (id) => JSON.parse(localStorage.getItem(`conquer.tokens.${id}`) ?? '[]') as string[],
    gameId,
  );

  // Bot spielt die Menschen (die KI zieht dazwischen selbst) bis zum Zug des Menschen, nach dem die KI folgt. Den
  // Übergabedialog bestätigt danach der Browser wie am echten Gerät.
  const { view } = await playToEnd(
    slowAi,
    gameId,
    tokens,
    map,
    20_000,
    (v) =>
      v.turn >= 1 &&
      kindOf(v, v.currentPlayer) === 'human' &&
      kindOf(v, successor(v)) === 'ai' &&
      v.hand.length > 0,
    CALM,
  );
  // Der Bot darf die Partie nicht vorher gewinnen (eine Missionspartie kann früh enden)
  expect(view.phase).not.toBe('gameOver');
  const human = view.players.find((p) => p.id === view.currentPlayer)!.name;

  // Übergabe an den Menschen, danach seine Karten und seine Mission
  const dialog = page.getByRole('dialog', { name: /Übergabe/ });
  await expect(dialog).toContainText(`Übergabe an ${human}`, { timeout: 30_000 });
  await page.keyboard.press('Enter');
  await expect(dialog).toHaveCount(0);
  await expect(page.getByText(/Deine Karten \(\d+\)/)).toBeVisible();
  await expect(page.locator('.mission')).toContainText('Deine geheime Mission');

  // Der Bot spielt dessen Zug zu Ende, danach ist die KI am Zug
  const atAi = await playToEnd(
    slowAi,
    gameId,
    tokens,
    map,
    20_000,
    (v) => kindOf(v, v.currentPlayer) === 'ai',
    CALM,
  );
  expect(atAi.view.phase).not.toBe('gameOver');
  const ai = atAi.view.players.find((p) => p.id === atAi.view.currentPlayer)!.name;
  // Vorbedingung (Review #40): Ein Mensch hält Karten, sonst wäre die Prüfung auf „Deine Karten“ trivial
  expect(atAi.view.players.some((p) => p.kind === 'human' && p.cards > 0)).toBe(true);

  // Während die KI zieht (500 ms je Aktion): kein Dialog, keine Karten, keine Mission eines Menschen
  await expect.poll(() => current(page)).toBe(ai);
  await expect(page.locator('header .status')).toContainText('(KI)');
  await expect(dialog).toHaveCount(0);
  await expect(page.getByText(/Deine Karten/)).toHaveCount(0);
  await expect(page.locator('.mission')).toHaveCount(0);
  expect(await current(page)).toBe(ai); // die Prüfungen liefen tatsächlich während des KI-Zugs

  // Danach Übergabe an den nächsten Menschen, nicht vorher
  await expect(dialog).toContainText('Übergabe an', { timeout: 60_000 });
  const next = await current(page);
  expect(next).not.toBe(ai);
  await expect(dialog).toContainText(`Übergabe an ${next}`);
});
