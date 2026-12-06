import { TestBed } from '@angular/core/testing';
import { PendingAttack, PlayerView } from '../core/protocol';
import { data, makeView } from '../../testing/map-fixture';
import { DEFENSE_SECONDS, DefenseDialog } from './defense-dialog';

describe('DefenseDialog (GR-A-08)', () => {
  const attack: PendingAttack = {
    from: 'brazil',
    to: 'north-africa',
    attackerDice: 3,
    defenderId: 1,
  };

  async function render(view: PlayerView) {
    vi.useFakeTimers();
    await TestBed.configureTestingModule({ imports: [DefenseDialog] }).compileComponents();
    const fixture = TestBed.createComponent(DefenseDialog);
    fixture.componentRef.setInput('view', view);
    fixture.componentRef.setInput('data', data);
    fixture.componentRef.setInput('attack', attack);
    const chosen: number[] = [];
    fixture.componentInstance.choose.subscribe((n) => chosen.push(n));
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    return { fixture, element, chosen };
  }

  afterEach(() => vi.useRealTimers());

  it('names attacker, lands and dice and offers one or two dice', async () => {
    const { element, chosen } = await render(
      makeView({ phase: 'awaitDefense' }, { 'north-africa': 4 }),
    );

    const dialog = element.querySelector('[role="alertdialog"]')!;
    expect(dialog.getAttribute('aria-modal')).toBe('true');
    expect(element.querySelector('#defense-text')?.textContent).toContain('Anna');
    expect(element.querySelector('#defense-text')?.textContent).toContain('3 Würfeln');
    const buttons = [...element.querySelectorAll('button')];
    expect(buttons.map((b) => b.textContent?.trim())).toEqual(['Mit 1 Würfel', 'Mit 2 Würfeln']);
    expect(element.querySelector('#defense-text')?.textContent).toContain('4 Einheiten');
    expect(buttons[1].classList).toContain('primary');

    buttons[0].click();
    expect(chosen).toEqual([1]);
  });

  it('counts the remaining time down as text', async () => {
    const { fixture, element } = await render(
      makeView({ phase: 'awaitDefense' }, { 'north-africa': 4 }),
    );
    expect(element.querySelector('.time')?.textContent).toContain(`Noch ${DEFENSE_SECONDS} s`);

    expect(element.querySelector('[role="status"]')?.textContent?.trim()).toBe('');

    vi.advanceTimersByTime(5000);
    fixture.detectChanges();
    expect(element.querySelector('.time')?.textContent).toContain(`Noch ${DEFENSE_SECONDS - 5} s`);

    vi.advanceTimersByTime((DEFENSE_SECONDS - 15) * 1000);
    fixture.detectChanges();
    expect(element.querySelector('[role="status"]')?.textContent).toContain('Noch 10 Sekunden');

    vi.advanceTimersByTime(10_000);
    fixture.detectChanges();
    expect(element.querySelector('.time')?.textContent).toContain('automatisch getroffen');
  });

  it('starts with the time left when it opens late and names the last round (E-55)', async () => {
    const { fixture, element } = await render(
      makeView({ phase: 'awaitDefense' }, { 'north-africa': 4 }),
    );
    fixture.componentRef.setInput('elapsed', 4);
    fixture.componentRef.setInput('previous', {
      attacker: [6, 4, 2],
      defender: [5, 3],
      attackerLosses: 1,
      defenderLosses: 1,
    });
    fixture.detectChanges();
    expect(element.querySelector('.time')?.textContent).toContain(`Noch ${DEFENSE_SECONDS - 4} s`);
    expect(element.querySelector('.previous')?.textContent).toContain('6-4-2 gegen 5-3');
    // Screenreader hören die letzte Runde beim Öffnen mit (Review #107)
    expect(element.querySelector('[role="alertdialog"]')?.getAttribute('aria-describedby')).toBe(
      'defense-previous defense-text',
    );
    expect(element.querySelector('#defense-previous')).not.toBeNull();
  });
});
