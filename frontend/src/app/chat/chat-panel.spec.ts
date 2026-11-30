import { TestBed } from '@angular/core/testing';
import { ChatMessage, ChatPanel, ChatResponse } from './chat-panel';

const msg = (sender: string, name: string, text: string): ChatMessage => ({
  scope: 'lobby',
  id: 'L',
  sender,
  name,
  text,
  at: '2026-11-30T10:00:00Z',
});

describe('ChatPanel', () => {
  async function render(send: (t: string) => Promise<ChatResponse>, messages: ChatMessage[] = []) {
    await TestBed.configureTestingModule({ imports: [ChatPanel] }).compileComponents();
    const fixture = TestBed.createComponent(ChatPanel);
    fixture.componentRef.setInput('messages', messages);
    fixture.componentRef.setInput('mine', 'a1');
    fixture.componentRef.setInput('send', send);
    await fixture.whenStable();
    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  it('shows messages as text in a log and marks the own ones', async () => {
    const { element } = await render(
      async () => ({ ok: true, errorCode: null }),
      [msg('a1', 'Anna', 'Hallo'), msg('b2', 'Ben', '<b>kein Markup</b>')],
    );
    const log = element.querySelector('[role="log"]')!;
    expect(log.getAttribute('aria-live')).toBe('polite');
    expect(log.querySelectorAll('ol > li.mine').length).toBe(1); // Einträge bleiben in einer Liste (axe: listitem)
    expect(log.querySelector('b')).toBeNull(); // Text, nie HTML
    expect(log.textContent).toContain('<b>kein Markup</b>');
  });

  it('sends the draft, clears it on success and explains a rejection', async () => {
    const sent: string[] = [];
    let answer: ChatResponse = { ok: true, errorCode: null };
    const { fixture, element } = await render(async (t) => {
      sent.push(t);
      return answer;
    });
    const input = element.querySelector<HTMLInputElement>('input[aria-label="Nachricht"]')!;
    expect(input.maxLength).toBe(200);

    input.value = '  Hallo  ';
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    expect(sent).toEqual(['Hallo']);
    expect(input.value).toBe('');

    answer = { ok: false, errorCode: 'chat.limited' };
    input.value = 'noch eins';
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    expect(element.querySelector('[role="alert"]')?.textContent).toContain('Zu viele Nachrichten');
    expect(input.value).toBe('noch eins');
  });

  it('explains the hub rate limit instead of a lost connection (Review #49)', async () => {
    const { fixture, element } = await render(async () => {
      throw new Error('HubException: rate.limited: Zu viele Anfragen');
    });
    const input = element.querySelector<HTMLInputElement>('input[aria-label="Nachricht"]')!;
    input.value = 'Hallo';
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    expect(element.querySelector('[role="alert"]')?.textContent).toContain('Zu viele Anfragen');
  });
});
