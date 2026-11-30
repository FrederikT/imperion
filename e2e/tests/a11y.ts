import AxeBuilder from '@axe-core/playwright';
import { Page, expect } from '@playwright/test';

/**
 * Prüfungen zur Barrierefreiheit (F-57, Schritte 13.4 und 14.3): axe-core mit den WCAG-2.2-AA-Regeln (E-27) und eigene
 * Prüfungen über den Accessibility-Baum von Chromium (CDP) und berechnete Stile. Die eigenen Prüfungen bleiben, weil sie
 * zusätzlich zählen, wie viele Texte tatsächlich geprüft wurden. Genutzt von `a11y.spec.ts`, `hotseat.spec.ts` (Dialoge) und
 * `online.spec.ts` (Lobby).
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
  'menuitemcheckbox',
  'menuitemradio',
  'option',
  'searchbox',
  'treeitem',
]);

interface AxNode {
  ignored: boolean;
  backendDOMNodeId?: number;
  role?: { value: string };
  name?: { value: string };
  properties?: { name: string; value: { value: unknown } }[];
}

/** Bedienelemente und Bilder ohne zugänglichen Namen (aus dem echten Accessibility-Baum), mit Element-Beschreibung. */
export async function unnamed(page: Page): Promise<string[]> {
  const cdp = await page.context().newCDPSession(page);
  const { nodes } = (await cdp.send('Accessibility.getFullAXTree')) as { nodes: AxNode[] };
  const missing = nodes
    .filter((n) => !n.ignored && n.role)
    .filter((n) => INTERACTIVE.has(n.role!.value) || n.role!.value === 'image')
    .filter((n) => !n.properties?.some((p) => p.name === 'hidden' && p.value.value === true))
    .filter((n) => !(n.name?.value ?? '').trim());
  const described: string[] = [];
  for (const n of missing) {
    let where = '';
    if (n.backendDOMNodeId) {
      const { node } = (await cdp.send('DOM.describeNode', {
        backendNodeId: n.backendDOMNodeId,
      })) as { node: { localName: string; attributes?: string[] } };
      const attrs = node.attributes ?? [];
      const attr = (name: string) => {
        const i = attrs.indexOf(name);
        return i >= 0 ? attrs[i + 1] : '';
      };
      where = ` <${node.localName}${attr('id') ? '#' + attr('id') : ''}${attr('class') ? '.' + attr('class').split(' ').join('.') : ''}>`;
    }
    described.push(n.role!.value + where);
  }
  await cdp.detach();
  return described;
}

export interface ContrastResult {
  /** Texte unter dem Mindestkontrast oder mit nicht lesbarem Farbformat */
  problems: string[];
  /** geprüfte Textelemente */
  checked: number;
  /** übersprungen: Hintergrundbild/Verlauf, halbtransparente Fläche oder Deckkraft unter 1 */
  skipped: number;
}

/**
 * Textkontrast nach WCAG 2.2 AA (4,5:1, große Schrift 3:1). Hintergrund: erste deckende Farbe der Vorfahren. Nicht
 * sicher Berechenbares wird übersprungen und gezählt; ein unbekanntes Farbformat ist ein Fehler, damit die Prüfung
 * nicht still ins Leere läuft (Review #56).
 */
export async function contrast(page: Page): Promise<ContrastResult> {
  await settle(page);
  return page.evaluate(() => {
    const result = { problems: [] as string[], checked: 0, skipped: 0 };
    const parse = (c: string): number[] | 'transparent' | 'unknown' => {
      if (c === 'transparent') {
        return 'transparent';
      }
      const m = c.match(/^rgba?\(([^)]+)\)$/);
      if (!m) {
        return 'unknown';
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
    /** Deckende Hintergrundfarbe, 'skip' (Bild, Verlauf, halbtransparent) oder 'unknown' (Farbformat). */
    const background = (el: Element): number[] | 'skip' | 'unknown' => {
      for (let e: Element | null = el; e; e = e.parentElement) {
        const style = getComputedStyle(e);
        if (style.backgroundImage !== 'none') {
          return 'skip';
        }
        const c = parse(style.backgroundColor);
        if (c === 'unknown') {
          return 'unknown';
        }
        if (c !== 'transparent' && c[3] >= 1) {
          return c;
        }
        if (c !== 'transparent' && c[3] > 0) {
          return 'skip';
        }
      }
      return [255, 255, 255, 1];
    };
    const opacity = (el: Element) => {
      let o = 1;
      for (let e: Element | null = el; e; e = e.parentElement) {
        o *= Number(getComputedStyle(e).opacity);
      }
      return o;
    };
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
        el.closest('button:disabled, [aria-disabled="true"]')
      ) {
        continue; // nicht wahrnehmbar oder deaktiviert (keine Kontrastpflicht)
      }
      const text = n.textContent.trim().slice(0, 40);
      const fg = parse(style.color);
      const bg = background(el);
      if (fg === 'unknown' || bg === 'unknown') {
        result.problems.push(`${text} (Farbformat unbekannt: ${style.color})`);
        continue;
      }
      if (fg === 'transparent' || fg[3] < 1 || bg === 'skip' || opacity(el) < 1) {
        result.skipped++;
        continue;
      }
      result.checked++;
      const [l1, l2] = [lum(fg), lum(bg)].sort((a, b) => b - a);
      const ratio = (l1 + 0.05) / (l2 + 0.05);
      const size = parseFloat(style.fontSize);
      const bold = Number(style.fontWeight) >= 700;
      const large = size >= 24 || (bold && size >= 18.66);
      if (ratio < (large ? 3 : 4.5)) {
        result.problems.push(`${text} (${ratio.toFixed(2)}:1)`);
      }
    }
    return result;
  });
}

/** Je Seite: eine h1, ein `main`, alle Bedienelemente benannt, Kontrast AA bei mindestens `minChecked` Texten. */
export async function checkPage(page: Page, minChecked = 5): Promise<void> {
  await expect(page.locator('h1')).toHaveCount(1);
  await expect(page.locator('main')).toHaveCount(1);
  await checkContent(page, minChecked);
}

/** WCAG-Regeln, die axe prüft (A und AA bis 2.2). */
const WCAG_TAGS = ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'];

/**
 * Endliche Animationen (z. B. Einblenden eines Dialogs) abwarten: Deckkraft unter 1 verfälscht beide Kontrastprüfungen
 * (Review #62).
 */
async function settle(page: Page): Promise<void> {
  await page.evaluate(() =>
    Promise.all(
      document
        .getAnimations()
        .filter((a) => a.effect?.getComputedTiming().iterations !== Infinity)
        .map((a) => a.finished.catch(() => undefined)),
    ),
  );
}

/** Verstöße laut axe-core als „Regel: Ziel“ (leer, wenn alles passt). */
export async function axeViolations(page: Page): Promise<string[]> {
  await settle(page);
  const { violations } = await new AxeBuilder({ page }).withTags(WCAG_TAGS).analyze();
  return violations.flatMap((v) => v.nodes.map((n) => `${v.id}: ${n.target.join(' ')}`));
}

/** Wie {@link checkPage}, ohne Überschrift und Landmarke (z. B. für einen offenen Dialog). */
export async function checkContent(page: Page, minChecked = 5): Promise<void> {
  expect(await axeViolations(page), 'Verstöße laut axe-core').toEqual([]);
  expect(await unnamed(page), 'Bedienelemente ohne Namen').toEqual([]);
  const c = await contrast(page);
  expect(c.problems, 'Texte mit zu geringem Kontrast').toEqual([]);
  expect(c.checked, `geprüfte Texte (übersprungen: ${c.skipped})`).toBeGreaterThanOrEqual(
    minChecked,
  );
}
