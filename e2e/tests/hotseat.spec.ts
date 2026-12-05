import { Page, expect, test } from '@playwright/test';
import { checkContent } from './a11y';
import { MapLogic, playToEnd } from './bot';

/**
 * M1-Abnahme (ROADMAP 7.9): 3-Spieler-Hotseat im Browser mit festem Seed. Setup, komplette Startaufstellung und die
 * erste Runde (Verstärken, Angreifen, Nachrücken, Bewegen/Zugende, Übergabe) laufen über die Oberfläche, Karte per
 * Tastatur. Den Rest bis zum Sieg spielt ein deterministischer Bot über den Hub (verkürzt die Laufzeit); der Browser
 * muss danach den Sieger anzeigen.
 */
const SEED = 20261114;

interface Land {
  id: string;
  owner: string;
  armies: number;
}

class GamePage {
  constructor(
    private readonly page: Page,
    private readonly neighbors: Map<string, string[]>,
  ) {}

  private readonly main = () => this.page.locator('main.game');

  async version(): Promise<number> {
    return Number(await this.main().getAttribute('data-version'));
  }

  async phase(): Promise<string> {
    return (await this.page.locator('header .phase-name strong').textContent())!.trim();
  }

  async currentPlayer(): Promise<string> {
    return (await this.page.locator('header .current .p-name').textContent())!.trim();
  }

  /** Lagebild aus den zugänglichen Namen der Länder („Brasilien, Spieler 1 (gelb), 3 Einheiten“). */
  async lands(): Promise<Map<string, Land>> {
    const raw = await this.page
      .locator('[data-territory]')
      .evaluateAll((els) =>
        els.map((e) => [e.getAttribute('data-territory')!, e.getAttribute('aria-label')!]),
      );
    return new Map(
      raw.map(([id, label]) => {
        const parts = label.split(', ');
        return [
          id,
          { id, owner: parts[1].replace(/ \(.*\)$/, ''), armies: parseInt(parts[2], 10) },
        ];
      }),
    );
  }

  foreignNeighbors(lands: Map<string, Land>, land: Land): Land[] {
    return this.neighbors
      .get(land.id)!
      .map((n) => lands.get(n)!)
      .filter((n) => n.owner !== land.owner);
  }

  /** Land per Tastatur wählen (Fokus + Enter), wie ohne Maus. */
  async choose(id: string): Promise<void> {
    await this.page.locator(`[data-territory="${id}"]`).focus();
    await this.page.keyboard.press('Enter');
  }

  /** Führt eine Aktion aus und wartet, bis der Server eine neue Version geschickt hat. */
  async act(click: () => Promise<void>): Promise<void> {
    const before = await this.version();
    await click();
    await expect.poll(() => this.version()).toBeGreaterThan(before);
  }

  button(name: string | RegExp) {
    return this.page.getByRole('button', { name, exact: true });
  }
}

test('3-Spieler-Hotseat vom Aufbau bis zum Sieg', async ({ page, request, baseURL }) => {
  const map = (await (await request.get('/api/maps/classic')).json()).logic as MapLogic;
  const neighbors = new Map<string, string[]>(map.territories.map((t) => [t.id, []]));
  for (const [a, b] of map.edges) {
    neighbors.get(a)!.push(b);
    neighbors.get(b)!.push(a);
  }
  const game = new GamePage(page, neighbors);

  // --- Titel (F-01): Menü führt zum Setup
  await page.goto('/');
  await expect(page).toHaveTitle('Imperion');
  await page.getByRole('link', { name: 'Neue Partie an diesem Gerät' }).click();
  await expect(page).toHaveURL(/\/new$/);

  // --- Aufbau: drei Menschen (Standard), fester Seed
  await page.goto(`/new?seed=${SEED}`);
  await expect(page).toHaveTitle('Imperion – Neue Partie');
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Imperion');
  // Sitz-Art wählbar (E-20), Standard Mensch
  await expect(page.getByLabel(/^Art von Spieler/)).toHaveCount(3);
  await expect(page.getByLabel('Art von Spieler 1')).toHaveValue('human');
  // Standard ist Missionen (E-42); dieser Test spielt bis zur Weltherrschaft
  await page.getByLabel('Siegbedingung').selectOption('worldDomination');
  await page.getByRole('button', { name: 'Partie starten' }).click();
  await expect(page).toHaveURL(/\/game\/[0-9a-f-]{36}$/);
  const gameId = page.url().split('/').pop()!;
  await expect(page.locator('[data-territory]')).toHaveCount(42);
  await expect(page.locator('main.game')).toHaveAttribute('data-version', /^\d+$/);

  // --- Startaufstellung komplett über die Oberfläche (je Aktion 1 Einheit, Spieler im Wechsel, keine Übergabe nötig)
  let placements = 0;
  while ((await game.phase()) === 'Startaufstellung') {
    const me = await game.currentPlayer();
    const lands = await game.lands();
    const own = [...lands.values()]
      .filter((l) => l.owner === me)
      .sort((a, b) => a.id.localeCompare(b.id));
    const front = own.find((l) => game.foreignNeighbors(lands, l).length > 0) ?? own[0];
    await game.choose(front.id);
    await expect(page.locator(`[data-territory="${front.id}"]`)).toHaveAttribute(
      'aria-pressed',
      'true',
    );
    await game.act(() => game.button('Hier setzen').click());
    placements++;
    expect(placements).toBeLessThan(200);
  }
  // 3 Spieler × 35 Einheiten − 42 Länder = 63 Setzaktionen
  expect(placements).toBe(63);
  await expect(page.locator('.log')).toContainText('setzt 1 auf');

  // --- Erste Runde: jeder Spieler verstärkt, greift an, bewegt und beendet den Zug über die Oberfläche
  let conquests = 0;
  let moves = 0;
  for (let round = 0; round < 3; round++) {
    // Übergabe zu Beginn jedes Zuges: Karten und Aktionen bleiben verdeckt, bis der Spieler bestätigt
    const dialog = page.getByRole('dialog', { name: /Übergabe/ });
    await expect(dialog).toBeVisible();
    await expect(page.locator('app-play-panel')).toHaveCount(0);
    const next = await game.currentPlayer();
    await expect(dialog).toContainText(`Übergabe an ${next}`);
    await expect(page.getByRole('button', { name: `Ich bin ${next}` })).toBeFocused();
    await checkContent(page, 1); // Übergabedialog (F-57)
    await page.keyboard.press('Enter');
    await expect(dialog).toHaveCount(0);
    await expect(page.locator('#panel-title')).toBeFocused();
    await expect.poll(() => game.phase()).toBe('Verstärken');
    const me = await game.currentPlayer();

    // Verstärken: alles auf das stärkste Frontland
    let lands = await game.lands();
    const front = [...lands.values()]
      .filter((l) => l.owner === me && game.foreignNeighbors(lands, l).length > 0)
      .sort((a, b) => b.armies - a.armies || a.id.localeCompare(b.id))[0];
    await game.choose(front.id);
    await game.act(() => game.button('Setzen').click());
    await expect.poll(() => game.phase()).toBe('Angreifen');

    // Angreifen: vom stärksten Land auf den schwächsten fremden Nachbarn, bis erobert oder nicht mehr möglich
    lands = await game.lands();
    const source = lands.get(front.id)!;
    const target = game
      .foreignNeighbors(lands, source)
      .sort((a, b) => a.armies - b.armies || a.id.localeCompare(b.id))[0];
    await game.choose(source.id);
    await game.choose(target.id);
    await expect(page.locator('app-play-panel')).toContainText('greift');
    // Kampfansicht (Schritt 10.4): öffnen, würfeln bis erobert oder nicht mehr möglich
    await game.button('Kampf beginnen').click();
    const battle = page.getByRole('dialog', { name: / gegen / });
    await expect(battle).toBeVisible();
    await checkContent(page, 6); // Kampfdialog vor dem ersten Wurf (F-57)
    for (let i = 0; i < 40; i++) {
      if ((await game.phase()) !== 'Angreifen' || (await game.lands()).get(source.id)!.armies < 2) {
        break;
      }
      await game.act(() => battle.getByRole('button', { name: /würfeln$/i }).click());
      // E-50: Der Verteidiger am selben Gerät wählt (hier immer das Maximum)
      const defense = page.getByRole('alertdialog', { name: 'Du wirst angegriffen' });
      if (await defense.isVisible()) {
        await game.act(() =>
          defense
            .getByRole('button', { name: /^Mit [12] Würfel/ })
            .last()
            .click(),
        );
      }
      await expect(battle).toContainText(/Verluste|erobert|nicht weiter angreifen/);
      if (i === 0) {
        await checkContent(page, 6); // Kampfdialog mit Würfelergebnis (F-57)
      }
    }
    if ((await game.phase()) === 'Nachrücken') {
      await checkContent(page, 6); // Kampfdialog beim Nachrücken mit Regler (F-57)
      await game.act(() => battle.getByRole('button', { name: 'Nachrücken' }).click());
      expect((await game.lands()).get(target.id)!.owner).toBe(me);
      conquests++;
    } else {
      // Schließen (nur noch 1 Einheit) oder Rückzug
      await battle.getByRole('button', { name: /^(Schließen|Rückzug)$/ }).click();
    }
    await expect(battle).toHaveCount(0);
    await game.act(() => game.button('Angriff beenden').click());
    await expect.poll(() => game.phase()).toBe('Bewegen');

    // Bewegen: von einem eigenen Land mit mindestens 2 Einheiten zu einem eigenen Nachbarn (beendet den Zug)
    lands = await game.lands();
    const mover = [...lands.values()]
      .filter((l) => l.owner === me && l.armies >= 2)
      .sort((a, b) => b.armies - a.armies || a.id.localeCompare(b.id))
      .find((l) => neighbors.get(l.id)!.some((n) => lands.get(n)!.owner === me));
    if (mover) {
      const to = neighbors
        .get(mover.id)!
        .filter((n) => lands.get(n)!.owner === me)
        .sort()[0];
      await game.choose(mover.id);
      await game.choose(to);
      await game.act(() =>
        game.button(/^Bewegen(, Zug beenden und Karte ziehen| und Zug beenden)$/).click(),
      );
      lands = await game.lands();
      expect(lands.get(mover.id)!.armies).toBe(1);
      moves++;
    } else {
      // mit Eroberung im Zug: „Zug beenden und Karte ziehen“
      await game.act(() => game.button(/^Zug beenden( und Karte ziehen)?$/).click());
    }
  }
  // Der feste Seed liefert mindestens eine Eroberung und eine Bewegung; ändert sich der Zufall, fällt das hier auf
  expect(conquests).toBeGreaterThan(0);
  expect(moves).toBeGreaterThan(0);
  await expect(page.locator('.log')).toContainText('greift');
  await expect(page.locator('.log')).toContainText('erobert');
  await expect(page.locator('.log')).toContainText('zieht');

  // --- Rest der Partie: deterministischer Bot über den Hub, der Browser bleibt verbunden
  const tokens = await page.evaluate(
    (id) => JSON.parse(localStorage.getItem(`conquer.tokens.${id}`) ?? '[]') as string[],
    gameId,
  );
  expect(tokens).toHaveLength(3);
  const { view, actions } = await playToEnd(baseURL!, gameId, tokens, map);
  expect(view.winner).not.toBeNull();
  test.info().annotations.push({
    type: 'bot',
    description: `${actions} Aktionen, Ende in Zug ${view.turn}`,
  });

  // --- Spielende im Browser
  await expect(page.locator('section.gameover')).toContainText('gewinnt die Partie!', {
    timeout: 30_000,
  });
  await checkContent(page, 3); // Ergebnisdialog (F-57), Rest der Seite ist inert
  await expect(page.locator('header .status')).toContainText('Spielende');
  const status = page.locator('table.players tbody tr td:last-child');
  await expect(status.filter({ hasText: 'Sieger' })).toHaveCount(1);
  await expect(status.filter({ hasText: 'ausgeschieden' })).toHaveCount(2);
  await expect(page.getByRole('dialog', { name: /Übergabe/ })).toHaveCount(0);
  await expect(page.locator('app-play-panel')).toContainText('Die Partie ist beendet.');
});
