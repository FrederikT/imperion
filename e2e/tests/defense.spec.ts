import { Browser, Page, expect, test } from '@playwright/test';
import { checkContent } from './a11y';
import * as signalR from '@microsoft/signalr';
import { randomUUID } from 'node:crypto';
import { MapLogic, playToEnd } from './bot';

/**
 * Schritt 14.4 (GR-A-08, E-28): In Online-Partien wählt der Verteidiger seine Würfel selbst. Zwei Geräte treffen sich in
 * einer Lobby; ein Bot spielt Startaufstellung und Verstärkung über den Hub, dann greift das Gerät am Zug über die
 * Oberfläche an und das andere verteidigt im Dialog.
 */
const SEED = 20261201;

async function lobbyGame(
  browser: Browser,
): Promise<{ anna: Page; ben: Page; close: () => Promise<void> }> {
  const annaContext = await browser.newContext();
  const benContext = await browser.newContext();
  const anna = await annaContext.newPage();
  const ben = await benContext.newPage();
  await anna.goto(`/online?seed=${SEED}`);
  await anna.getByLabel('Dein Name').fill('Anna');
  await anna.getByRole('button', { name: 'Lobby anlegen' }).click();
  const code = (await anna.locator('.code-value').textContent())!.trim();
  await ben.goto('/online');
  await ben.getByLabel('Dein Name').fill('Ben');
  await ben.getByLabel('Einladungscode').fill(code);
  await ben.getByRole('button', { name: 'Beitreten', exact: true }).click();
  await ben.getByRole('button', { name: 'Bereit', exact: true }).click();
  await expect(anna.getByRole('button', { name: 'Partie starten' })).toBeEnabled();
  await anna.getByRole('button', { name: 'Partie starten' }).click();
  await expect(ben).toHaveURL(/\/game\//);
  await expect(anna).toHaveURL(ben.url());
  return {
    anna,
    ben,
    close: async () => {
      await annaContext.close();
      await benContext.close();
    },
  };
}

const tokensOf = (page: Page, gameId: string) =>
  page.evaluate(
    (id) => JSON.parse(localStorage.getItem(`conquer.tokens.${id}`) ?? '[]') as string[],
    gameId,
  );

test('Online wählt der Verteidiger seine Würfel selbst', async ({ browser, request, baseURL }) => {
  const map = (await (await request.get('/api/maps/classic')).json()).logic as MapLogic;
  const neighbors = new Map<string, string[]>(map.territories.map((t) => [t.id, []]));
  for (const [a, b] of map.edges) {
    neighbors.get(a)!.push(b);
    neighbors.get(b)!.push(a);
  }
  const { anna, ben, close } = await lobbyGame(browser);
  try {
    const gameId = anna.url().split('/game/')[1];
    const a = await tokensOf(anna, gameId);
    const b = await tokensOf(ben, gameId);
    const tokens = [...a, ...b].filter((t) => !!t); // jedes Gerät hält nur seinen Sitz

    // Startaufstellung per Bot bis zur ersten Verstärkung; dann alles auf ein eigenes Land neben einem fremden mit
    // mindestens 2 Einheiten, damit der Verteidiger eine echte Wahl hat
    const { view: reinforce } = await playToEnd(
      baseURL!,
      gameId,
      tokens,
      map,
      5_000,
      (v) => v.phase === 'reinforce',
    );
    const me = reinforce.currentPlayer;
    const at = new Map(reinforce.territories.map((t) => [t.id, t]));
    const pair = reinforce.territories
      .filter((t) => t.owner === me)
      .flatMap((t) =>
        neighbors
          .get(t.id)!
          .filter((n) => at.get(n)!.owner !== me && at.get(n)!.armies >= 2)
          .map((n) => ({ from: t.id, to: n })),
      )[0];
    expect(pair, 'Angriff mit echter Verteidigerwahl möglich').toBeTruthy();
    const hub = new signalR.HubConnectionBuilder().withUrl(`${baseURL}/hubs/game`).build();
    await hub.start();
    try {
      await hub.invoke('Attach', gameId, tokens);
      const placed = await hub.invoke<{ accepted: boolean; errorCode: string | null }>(
        'SubmitAction',
        gameId,
        me,
        randomUUID(),
        reinforce.version,
        { type: 'placeArmies', territoryId: pair.from, count: reinforce.placementQuota },
      );
      expect(placed.accepted, placed.errorCode ?? '').toBe(true);
    } finally {
      await hub.stop();
    }
    const view = { version: reinforce.version + 1 };
    const name = reinforce.players.find((p) => p.id === me)!.name;
    const [attacker, defender] = name === 'Anna' ? [anna, ben] : [ben, anna];
    // Angreifer: Länder wählen, Kampf öffnen, würfeln
    await expect(attacker.locator('main.game')).toHaveAttribute(
      'data-version',
      String(view.version),
    );
    for (const id of [pair.from, pair.to]) {
      await attacker.locator(`[data-territory="${id}"]`).focus();
      await attacker.keyboard.press('Enter');
    }
    await attacker.getByRole('button', { name: 'Kampf beginnen', exact: true }).click();
    const battle = attacker.getByRole('dialog', { name: / gegen / });
    await battle.getByRole('button', { name: /würfeln$/i }).click();
    await expect(battle).toContainText('Der Verteidiger wählt seine Würfel');

    // Verteidiger: Dialog mit Fokus auf der ersten Wahl, barrierefrei, Wahl 1
    const dialog = defender.getByRole('alertdialog', { name: 'Du wirst angegriffen' });
    await expect(dialog).toBeVisible();
    await expect(dialog).toContainText('Noch');
    await checkContent(defender, 3);
    // Fokus auf der Empfehlung (Maximum); gewählt wird per Tastatur das Minimum
    await expect(dialog.getByRole('button', { name: 'Mit 2 Würfeln' })).toBeFocused();
    await defender.keyboard.press('Shift+Tab');
    await expect(dialog.getByRole('button', { name: 'Mit 1 Würfel' })).toBeFocused();
    await defender.keyboard.press('Enter');
    await expect(dialog).toHaveCount(0);
    await expect(defender.locator('#panel-title')).toBeFocused(); // Fokus kehrt ins Aktionsfeld zurück

    // Angreifer sieht das Ergebnis mit einem Verteidigerwürfel
    await expect(battle).toContainText(/Verluste|erobert|nicht weiter angreifen/);
    await expect(attacker.locator('.log')).toContainText('wählt die Verteidigung');
  } finally {
    await close();
  }
});
