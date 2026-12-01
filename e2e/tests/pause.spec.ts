import { Browser, Page, expect, test } from '@playwright/test';
import { checkContent } from './a11y';

/**
 * Schritt 14.5 (GR-P, E-32): Pause in Online-Partien. Anna beantragt 5 Minuten, Ben stimmt zu; vorzeitig geht es nur
 * weiter, wenn beide zustimmen.
 */
const SEED = 20261202;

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

test('Online-Pause mit Zustimmung und vorzeitigem Weiter nur mit allen', async ({ browser }) => {
  const { anna, ben, close } = await lobbyGame(browser);
  try {
    // Anna beantragt per Tastatur 5 Minuten
    await anna.locator('.pause-menu summary').click();
    await anna.getByRole('button', { name: '5 Minuten', exact: true }).click();
    await expect(anna.locator('.pause-status')).toContainText('warte auf Zustimmung von Ben');

    // Ben: Dialog mit Fokus auf „Zustimmen“, barrierefrei
    const question = ben.getByRole('alertdialog', { name: 'Pause?' });
    await expect(question).toContainText('Anna möchte die Partie für 5 Minuten pausieren');
    await checkContent(ben, 2);
    await expect(question.getByRole('button', { name: 'Zustimmen' })).toBeFocused();
    await ben.keyboard.press('Enter');

    // Beide sehen die Pause; Chat bleibt erreichbar
    for (const page of [anna, ben]) {
      const pause = page.getByRole('dialog', { name: 'Pause' });
      await expect(pause).toContainText('Pause bis');
      await expect(pause).toContainText('0 von 2');
      await expect(pause.getByLabel('Nachricht')).toBeVisible();
    }
    await checkContent(anna, 3);

    // Vorzeitig: erst Anna, dann Ben
    await anna.getByRole('button', { name: 'Vorzeitig weiterspielen' }).click();
    await expect(anna.getByRole('button', { name: 'Du willst weiterspielen' })).toBeVisible();
    await expect(ben.getByRole('dialog', { name: 'Pause' })).toContainText('1 von 2');
    await ben.getByRole('button', { name: 'Vorzeitig weiterspielen' }).click();
    for (const page of [anna, ben]) {
      await expect(page.getByRole('dialog', { name: 'Pause' })).toHaveCount(0);
      await expect(page.locator('.log')).toContainText('Die Pause ist vorbei');
    }
  } finally {
    await close();
  }
});
