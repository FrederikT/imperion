import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TokenStore } from '../core/token-store';
import { CreditsPage } from './credits-page';
import { RulesPage } from './rules-page';
import { TitlePage } from './title-page';

describe('TitlePage (F-01)', () => {
  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
  });

  async function render() {
    const fixture = TestBed.createComponent(TitlePage);
    await fixture.whenStable();
    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  it('shows the menu with new game, online, rules, settings and credits', async () => {
    const { element } = await render();
    const links = [...element.querySelectorAll('nav[aria-label="Hauptmenü"] a')].map((a) => [
      a.textContent?.trim(),
      a.getAttribute('href'),
    ]);
    expect(links).toEqual([
      ['Neue Partie an diesem Gerät', '/new'],
      ['Online spielen', '/online'],
      ['Spielregeln', '/rules'],
      ['Einstellungen', '/settings'],
      ['Credits', '/credits'],
    ]);
    expect(element.querySelector('h1')?.textContent).toContain('Imperion');
    expect(element.querySelector('.saved')).toBeNull();
  });

  it('lists the own games and forgets one (F-37)', async () => {
    const store = TestBed.inject(TokenStore);
    store.save('a', ['t1'], 'Anna, Ben');
    store.save('b', ['t2'], 'Online: Cem');
    const { fixture, element } = await render();

    const items = () => [...element.querySelectorAll('.saved li')];
    expect(items().map((li) => li.querySelector('strong')?.textContent)).toEqual([
      'Online: Cem',
      'Anna, Ben',
    ]);
    expect(items()[0].querySelector('a')?.getAttribute('href')).toBe('/game/b');

    (items()[0].querySelector('button') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(items().map((li) => li.querySelector('strong')?.textContent)).toEqual(['Anna, Ben']);
    expect(store.load('b')).toEqual([]);
  });
});

describe('RulesPage and CreditsPage (F-02, F-56)', () => {
  beforeEach(() => TestBed.configureTestingModule({ providers: [provideRouter([])] }));

  it('shows the rule sections and tables', async () => {
    const fixture = TestBed.createComponent(RulesPage);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const toc = [...element.querySelectorAll('nav[aria-label="Inhalt"] a')];
    expect(toc.length).toBe(6);
    for (const a of toc) {
      const id = a.getAttribute('href')!.split('#')[1];
      expect(element.querySelector(`[id="${id}"]`)).not.toBeNull(); // Sprungziel vorhanden
    }
    expect([...element.querySelectorAll('h2')].map((h) => h.textContent)).toEqual([
      'Ziel',
      'Aufbau',
      'Ein Zug',
      'Karten',
      'Ausscheiden und Spielende',
      'Online und Bedienung',
    ]);
    expect(element.querySelectorAll('table tbody tr').length).toBe(5 + 6);
  });

  it('names the CC-BY music with license link', async () => {
    const fixture = TestBed.createComponent(CreditsPage);
    await fixture.whenStable();
    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('Mechanolith');
    expect(text).toContain('Final Battle of the Dark Wizards');
    expect(text).toContain('Kevin MacLeod');
    expect(text).toContain('Creative Commons: By Attribution 4.0');
  });
});
