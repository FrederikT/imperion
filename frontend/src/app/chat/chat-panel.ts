import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  effect,
  input,
  signal,
  viewChild,
} from '@angular/core';

/** Chatnachricht (Server: ChatMessage). */
export interface ChatMessage {
  scope: 'lobby' | 'game';
  id: string;
  sender: string;
  name: string;
  text: string;
  at: string;
}

export interface ChatResponse {
  ok: boolean;
  errorCode: string | null;
}

export const CHAT_MAX_LENGTH = 200;

const CHAT_ERRORS: Record<string, string> = {
  'chat.empty': 'Leere Nachricht.',
  'chat.tooLong': `Höchstens ${CHAT_MAX_LENGTH} Zeichen.`,
  'chat.limited': 'Zu viele Nachrichten, bitte kurz warten.',
  'rate.limited': 'Zu viele Anfragen, bitte kurz warten.',
  'lobby.notMember': 'Du bist nicht (mehr) in dieser Lobby.',
  'session.notAuthorized': 'Gerade kann von diesem Gerät niemand schreiben.',
};

/**
 * Chat (F-10) für Lobby und Online-Partie: nur neue Nachrichten (kein Verlauf), Text statt Markup, Länge begrenzt.
 * Neue Nachrichten werden über `role="log"` höflich angesagt.
 */
@Component({
  selector: 'app-chat-panel',
  template: `
    <section class="panel chat" aria-labelledby="chat-title">
      <h2 id="chat-title" class="panel-title">Chat</h2>
      <!-- Log um die Liste, nicht auf ihr: role="log" auf <ol> nähme den <li> ihre Liste (axe: listitem) -->
      <div class="messages" role="log" aria-live="polite" #list>
        <ol>
          @for (m of messages(); track $index) {
            <li [class.mine]="m.sender === mine()">
              <strong
                ><bdi>{{ m.name }}</bdi></strong
              >: <bdi class="text">{{ m.text }}</bdi>
            </li>
          } @empty {
            <li class="hint">Noch keine Nachrichten.</li>
          }
        </ol>
      </div>
      <form class="row" (submit)="$event.preventDefault(); submit()">
        <input
          #field
          type="text"
          aria-label="Nachricht"
          [attr.maxlength]="maxLength"
          autocomplete="off"
          [value]="draft()"
          (input)="draft.set($any($event.target).value)"
        />
        <button type="submit" [disabled]="busy() || !draft().trim()">Senden</button>
      </form>
      @if (error(); as message) {
        <p class="alert warn" role="alert">{{ message }}</p>
      }
    </section>
  `,
  styles: `
    :host {
      display: contents;
    }
    .chat {
      display: grid;
      gap: 0.5rem;
    }
    .messages {
      max-height: 12rem;
      overflow: auto;
      font-size: 0.93rem;
      line-height: 1.35;
    }
    .messages li {
      overflow: hidden;
      padding: 0.2rem 0;
      border-bottom: 1px dotted var(--rule);
      overflow-wrap: anywhere;
    }
    .messages li.mine {
      box-shadow: inset 3px 0 0 var(--magenta);
      padding-left: 0.5rem;
    }
    form input {
      flex: 1;
      min-width: 0;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ChatPanel {
  readonly messages = input.required<readonly ChatMessage[]>();
  /** Absender-Kennung dieses Geräts (Hervorhebung eigener Nachrichten). */
  readonly mine = input<string | null>(null);
  readonly send = input.required<(text: string) => Promise<ChatResponse>>();

  readonly maxLength = CHAT_MAX_LENGTH;
  readonly draft = signal('');
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);

  private readonly list = viewChild<ElementRef<HTMLElement>>('list');
  private readonly field = viewChild<ElementRef<HTMLInputElement>>('field');

  constructor() {
    // Neue Nachricht: nur ans Ende scrollen, wenn die Liste schon unten stand (sonst liest jemand weiter oben)
    effect(() => {
      this.messages();
      const el = this.list()?.nativeElement;
      if (el) {
        const atEnd = el.scrollHeight - el.scrollTop - el.clientHeight < 24;
        if (atEnd) {
          setTimeout(() => (el.scrollTop = el.scrollHeight));
        }
      }
    });
  }

  async submit(): Promise<void> {
    const text = this.draft().trim();
    if (!text) {
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    try {
      const r = await this.send()(text);
      if (r.ok) {
        this.draft.set('');
      } else {
        this.error.set(
          (r.errorCode && CHAT_ERRORS[r.errorCode]) ?? `Nicht gesendet (${r.errorCode}).`,
        );
      }
    } catch (e) {
      // Das Ratenlimit des Hubs wirft (HubException „rate.limited: …“), statt einen Fehlercode zu liefern
      this.error.set(
        String(e).includes('rate.limited')
          ? CHAT_ERRORS['rate.limited']
          : 'Keine Verbindung zum Server.',
      );
    } finally {
      this.busy.set(false);
      setTimeout(() => this.field()?.nativeElement.focus()); // Fokus bleibt im Eingabefeld
    }
  }
}
