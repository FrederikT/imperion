import { Page, expect, test } from '@playwright/test';

/**
 * Barrierefreiheit (F-57, Schritt 13.4) ohne zusätzliche Abhängigkeit: Prüfungen über den Accessibility-Baum von
 * Chromium (CDP) und berechnete Stile. Je Seite: genau eine Überschrift h1, ein `main`, jedes Bedienelement mit
 * zugänglichem Namen, Bilder mit Alternativtext, Textkontrast nach WCAG 2.2 AA (4,5:1, große Schrift 3:1).
 */

const INTERACTIVE = new Set([
  'button',
  'link',
  'textbox',
  'combobox',
  'checkbox',
  'radio',
  'slider',
  'spinbutton',
  'listbox',
  'switch',
  'tab',
  'menuitem',
]);

interface AxNode {
  ignored: boolean;
  role?: { value: string };
  name?: { value: string };
  properties?: { name: string; value: { value: unknown } }[];
}

/** Bedienelemente und Bilder ohne zugänglichen Namen (aus dem echten Accessibility-Baum). */
async function unnamed(page: Page): Promise<string[]> {
  const cdp = await page.context().newCDPSession(page);
  const { nodes } = (await cdp.send('Accessibility.getFullAXTree')) as { nodes: AxNode[] };
  await cdp.detach();
  return nodes
    .filter((n) => !n.ignored && n.role)
    .filter((n) => INTERACTIVE.has(n.role!.value) || n.role!.value === 'image')
    .filter((n) => !n.properties?.some((p) => p.name === 'hidden' && p.value.value === true))
    .filter((n) => !(n.name?.value ?? '').trim())
    .map((n) => n.role!.value);
}

/** Sichtbare Texte mit zu geringem Kontrast (Hintergrund: erste deckende Farbe der Vorfahren). */
async function lowContrast(page: Page): Promise<string[]> {
  return page.evaluate(() => {
    const parse = (c: string): number[] | null => {
      const m = c.match(/rgba?\(([^)]+)\)/);
      if (!m) {
        return null;
      }
      const [r, g, b, a = 1] = m[1]
        .split(/[ ,/]+/)
        .filter(Boolean)
        .map(Number);
      return [r, g, b, a];
    };
    const lum = ([r, g, b]: number[]) => {
      const f = (v: number) => {
        const s = v / 255;
        return s <= 0.03928 ? s / 12.92 : ((s + 0.055) / 1.055) ** 2.4;
      };
      return 0.2126 * f(r) + 0.7152 * f(g) + 0.0722 * f(b);
    };
    const background = (el: Element | null): number[] | null => {
      for (let e = el; e; e = e.parentElement) {
        const style = getComputedStyle(e);
        if (style.backgroundImage !== 'none' && !style.backgroundImage.startsWith('linear')) {
          return null; // Bild: nicht berechenbar
        }
        const c = parse(style.backgroundColor);
        if (c && c[3] >= 1) {
          return c;
        }
        if (c && c[3] > 0) {
          return null; // halbtransparent: nicht sicher berechenbar
        }
      }
      return [255, 255, 255, 1];
    };
    const problems: string[] = [];
    const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
    const seen = new Set<Element>();
    for (let n = walker.nextNode(); n; n = walker.nextNode()) {
      const el = n.parentElement;
      if (!el || seen.has(el) || !n.textContent?.trim()) {
        continue;
      }
      seen.add(el);
      const style = getComputedStyle(el);
      const rect = el.getBoundingClientRect();
      if (
        style.visibility === 'hidden' ||
        rect.width === 0 ||
        rect.height === 0 ||
        el.closest('svg, [aria-hidden="true"], .visually-hidden, [inert]') ||
        Number(style.opacity) < 1
      ) {
        continue;
      }
      const fg = parse(style.color);
      const bg = background(el);
      if (!fg || !bg || fg[3] < 1) {
        continue;
      }
      const [l1, l2] = [lum(fg), lum(bg)].sort((a, b) => b - a);
      const ratio = (l1 + 0.05) / (l2 + 0.05);
      const size = parseFloat(style.fontSize);
      const bold = Number(style.fontWeight) >= 700;
      const large = size >= 24 || (bold && size >= 18.66);
      const disabled = el.closest('button:disabled, [aria-disabled="true"]');
      if (!disabled && ratio < (large ? 3 : 4.5)) {
        problems.push(`${n.textContent.trim().slice(0, 40)} (${ratio.toFixed(2)}:1)`);
      }
    }
    return problems;
  });
}

async function check(page: Page): Promise<void> {
  await expect(page.locator('h1')).toHaveCount(1);
  await expect(page.locator('main')).toHaveCount(1);
  expect(await unnamed(page), 'Bedienelemente ohne Namen').toEqual([]);
  expect(await lowContrast(page), 'Texte mit zu geringem Kontrast').toEqual([]);
}

for (const [path, heading] of [
  ['/', 'Risiko'],
  ['/new', 'Risiko'],
  ['/online', 'Online spielen'],
  ['/rules', 'Spielregeln'],
  ['/settings', 'Einstellungen'],
  ['/credits', 'Credits'],
] as const) {
  test(`Barrierefreiheit: ${path}`, async ({ page }) => {
    await page.goto(path);
    await expect(page.locator('h1')).toContainText(heading);
    await check(page);
  });
}

test('Barrierefreiheit: Partie und Karte per Tastatur', async ({ page }) => {
  await page.goto('/new?seed=20261130');
  await page.getByRole('button', { name: 'Partie starten' }).click();
  await expect(page).toHaveURL(/\/game\/[0-9a-f-]{36}$/);
  await expect(page.locator('[data-territory]')).toHaveCount(42);
  await check(page);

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
  expect(await unnamed(page)).toEqual(['button']);
  expect((await lowContrast(page)).join()).toContain('Kaum lesbar');
});
