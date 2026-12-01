import { TestBed } from '@angular/core/testing';
import { PauseRequestedMessage, PauseState, PlayerView } from '../core/protocol';
import { makeView } from '../../testing/map-fixture';
import { PauseRequestDialog, PauseView, voters } from './pause-dialog';

describe('Pause (GR-P)', () => {
  const view = makeView({ phase: 'attack' });

  async function renderView(pause: PauseState, seat = 0, v: PlayerView = view) {
    await TestBed.configureTestingModule({ imports: [PauseView] }).compileComponents();
    const fixture = TestBed.createComponent(PauseView);
    fixture.componentRef.setInput('view', v);
    fixture.componentRef.setInput('pause', pause);
    fixture.componentRef.setInput('seat', seat);
    const out: string[] = [];
    fixture.componentInstance.vote.subscribe(() => out.push('vote'));
    fixture.componentInstance.continueGame.subscribe(() => out.push('continue'));
    await fixture.whenStable();
    return { element: fixture.nativeElement as HTMLElement, out };
  }

  it('counts only active humans as voters', () => {
    const v = makeView({}, {}, {});
    v.players[1] = { ...v.players[1], resigned: true };
    expect(voters(v)).toEqual([0]);
  });

  it('before the time is up offers the early vote with the count of all', async () => {
    const until = new Date(Date.now() + 10 * 60_000).toISOString();
    const { element, out } = await renderView({ until, requestedBy: 0, resumeVotes: [1] });

    expect(element.querySelector('[role="dialog"]')?.getAttribute('aria-modal')).toBe('true');
    expect(element.textContent).toContain('1 von 2 wollen vorzeitig weiterspielen');
    expect(element.querySelector('[role="status"]')?.textContent).toContain('1 von 2');
    const button = element.querySelector<HTMLButtonElement>('button.primary')!;
    expect(button.textContent?.trim()).toBe('Vorzeitig weiterspielen');
    button.click();
    expect(out).toEqual(['vote']);
  });

  it('shows the own vote and does not send it twice', async () => {
    const until = new Date(Date.now() + 10 * 60_000).toISOString();
    const { element, out } = await renderView({ until, requestedBy: 0, resumeVotes: [0] });

    const button = element.querySelector<HTMLButtonElement>('button.primary')!;
    expect(button.getAttribute('aria-disabled')).toBe('true');
    button.click();
    expect(out).toEqual([]);
  });

  it('after the time is up lets anyone continue', async () => {
    const until = new Date(Date.now() - 1000).toISOString();
    const { element, out } = await renderView({ until, requestedBy: 0, resumeVotes: [] }, 1);

    expect(element.querySelector('#pause-text')?.textContent).toContain(
      'Jeder kann jetzt weiterspielen',
    );
    element.querySelector<HTMLButtonElement>('button.primary')!.click();
    expect(out).toEqual(['continue']);
  });

  it('asks the others to agree or reject', async () => {
    await TestBed.configureTestingModule({ imports: [PauseRequestDialog] }).compileComponents();
    const fixture = TestBed.createComponent(PauseRequestDialog);
    const request: PauseRequestedMessage = {
      gameId: 'g',
      requestId: 'r',
      seat: 0,
      minutes: 15,
      expiresAt: new Date().toISOString(),
      pending: [1],
    };
    fixture.componentRef.setInput('view', view);
    fixture.componentRef.setInput('request', request);
    const answers: boolean[] = [];
    fixture.componentInstance.answer.subscribe((a) => answers.push(a));
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;

    expect(element.querySelector('#pause-request-text')?.textContent).toContain('Anna möchte');
    expect(element.querySelector('#pause-request-text')?.textContent).toContain('15 Minuten');
    const [accept, reject] = [...element.querySelectorAll('button')];
    reject.click();
    accept.click();
    expect(answers).toEqual([false, true]);
  });
});
