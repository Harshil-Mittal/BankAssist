import { ChangeDetectionStrategy, Component, ElementRef, afterRenderEffect, computed, inject, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButton, MatIconButton } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { Router } from '@angular/router';
import { ApiService } from '../core/api.service';
import { errorMessage } from '../core/errors';
import { ChatMessage, ChatReply } from '../core/models';

interface Turn extends ChatMessage { suggestTicket?: boolean; ticketSubject?: string | null; sample?: boolean; }

const SUGGESTIONS = ['Which documents are still needed?', 'What is the status of my application?', 'What are your fixed deposit rates?', 'How do I report a suspicious transaction?'];
const MAX_SENT = 12;

/** Ask BankAssist: answers from the bank's products and the customer's own requests. Conversations stay in the browser. */
@Component({
  selector: 'app-help-chat',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, MatButton, MatIcon, MatIconButton],
  template: `
    @if (open()) {
      <section class="panel-chat" role="dialog" aria-labelledby="chat-title" (keydown.escape)="open.set(false)">
        <header>
          <div><h2 id="chat-title">Ask BankAssist</h2><p class="small">Answers come from AI and can be wrong. Never share passwords, OTPs or card numbers.</p></div>
          <button matIconButton type="button" aria-label="Close" (click)="open.set(false)"><mat-icon>close</mat-icon></button>
        </header>
        <div class="log" #log aria-live="polite">
          @if (!turns().length) {
            <p class="hello">Hello! Ask me about our products and rates, your applications or your support requests.</p>
            <div class="chips">@for (q of suggestions; track q) { <button type="button" (click)="send(q)">{{ q }}</button> }</div>
          }
          @for (turn of turns(); track $index) {
            <div class="msg" [class.me]="turn.fromCustomer">
              <p>{{ turn.text }}</p>
              @if (turn.suggestTicket) {
                <button matButton="outlined" type="button" (click)="openTicket(turn)"><mat-icon>support_agent</mat-icon>Open a support request</button>
              }
              @if (turn.sample) { <span class="small muted">Sample answer, no AI model was called</span> }
            </div>
          }
          @if (busy()) { <div class="msg typing" aria-label="Writing an answer"><span></span><span></span><span></span></div> }
          @if (problem()) { <div class="notice bad" role="alert">{{ problem() }}</div> }
        </div>
        <form (ngSubmit)="send(draft())">
          <label class="sr-only" for="chat-input">Your question</label>
          <textarea id="chat-input" rows="1" maxlength="1000" placeholder="Type your question" [ngModel]="draft()" (ngModelChange)="draft.set($event)" name="draft"
            (keydown.enter)="$event.preventDefault(); send(draft())"></textarea>
          <button matIconButton type="submit" aria-label="Send" [disabled]="busy() || !draft().trim()"><mat-icon>send</mat-icon></button>
        </form>
      </section>
    }
    <button class="launcher" matButton="filled" type="button" [attr.aria-expanded]="open()" (click)="open.set(!open())">
      <mat-icon>{{ open() ? 'close' : 'chat' }}</mat-icon><span>{{ open() ? 'Close' : 'Ask BankAssist' }}</span>
    </button>
  `,
  styles: `
    :host { position: fixed; right: 20px; bottom: 20px; z-index: 900; display: grid; justify-items: end; gap: 12px; }
    .launcher { border-radius: 999px; height: 48px; padding: 0 20px; box-shadow: 0 6px 20px rgb(0 0 0 / .18); }
    .panel-chat { width: 380px; height: min(580px, calc(100dvh - 110px)); display: grid; grid-template-rows: auto 1fr auto;
      background: var(--surface); border: 1px solid var(--line); border-radius: var(--radius); box-shadow: 0 12px 40px rgb(0 0 0 / .2); overflow: hidden; }
    header { display: flex; gap: 8px; align-items: flex-start; padding: 14px 8px 12px 16px; background: var(--surface-2); border-bottom: 1px solid var(--line); }
    header div { flex: 1; } header h2 { font-size: 1rem; } header p { color: var(--muted); margin-top: 2px; }
    .log { overflow-y: auto; padding: 14px; display: flex; flex-direction: column; gap: 10px; }
    .hello { color: var(--text-2); }
    .chips { display: flex; flex-wrap: wrap; gap: 6px; }
    .chips button { font: inherit; font-size: .85rem; padding: 6px 12px; border-radius: 999px; border: 1px solid var(--line); background: var(--surface); color: var(--text); cursor: pointer; text-align: left; }
    .chips button:hover { background: var(--surface-2); }
    .msg { max-width: 88%; align-self: flex-start; display: grid; gap: 8px; padding: 9px 12px; border-radius: 10px; background: var(--surface-2); border: 1px solid var(--line); }
    .msg p { white-space: pre-line; overflow-wrap: anywhere; }
    .msg.me { align-self: flex-end; background: var(--brand); color: #fff; border-color: transparent; }
    .msg button { justify-self: start; }
    .typing { flex-direction: row; display: flex; gap: 4px; padding: 12px 14px; }
    .typing span { width: 6px; height: 6px; border-radius: 50%; background: var(--muted); animation: blink 1.2s infinite; }
    .typing span:nth-child(2) { animation-delay: .2s; } .typing span:nth-child(3) { animation-delay: .4s; }
    @keyframes blink { 0%, 80%, 100% { opacity: .25; } 40% { opacity: 1; } }
    form { display: flex; gap: 4px; align-items: flex-end; padding: 10px 8px 10px 14px; border-top: 1px solid var(--line); }
    textarea { flex: 1; resize: none; border: 1px solid var(--line); border-radius: 8px; padding: 9px 10px; font: inherit; background: var(--surface); color: var(--text); max-height: 120px; field-sizing: content; }
    textarea:focus { outline: 2px solid var(--brand); outline-offset: -1px; }
    .sr-only { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); }
    @media (max-width: 600px) {
      :host { right: 12px; bottom: 12px; }
      .panel-chat { position: fixed; inset: 0; width: auto; height: 100dvh; border-radius: 0; border: 0; }
      :host:has(.panel-chat) .launcher { display: none; }
      .launcher span { display: none; } .launcher { width: 52px; height: 52px; padding: 0; min-width: 0; }
    }
    @media (prefers-reduced-motion: reduce) { .typing span { animation: none; opacity: .6; } }
  `,
})
export class HelpChat {
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  private readonly log = viewChild<ElementRef<HTMLElement>>('log');

  protected readonly suggestions = SUGGESTIONS;
  protected readonly open = signal(false);
  protected readonly turns = signal<Turn[]>([]);
  protected readonly draft = signal('');
  protected readonly busy = signal(false);
  protected readonly problem = signal('');
  private readonly count = computed(() => this.turns().length + (this.busy() ? 1 : 0));

  constructor() {
    afterRenderEffect(() => {
      this.count();
      this.problem();
      const element = this.log()?.nativeElement;
      element?.scrollTo({ top: element.scrollHeight });
    });
  }

  protected async send(text: string): Promise<void> {
    const question = text.trim();
    if (!question || this.busy()) return;
    this.turns.update((turns) => [...turns, { fromCustomer: true, text: question }]);
    this.draft.set('');
    this.problem.set('');
    this.busy.set(true);
    try {
      const messages = this.turns().slice(-MAX_SENT).map(({ fromCustomer, text }) => ({ fromCustomer, text }));
      const reply: ChatReply = await this.api.chat(messages);
      this.turns.update((turns) => [...turns, {
        fromCustomer: false, text: reply.reply, suggestTicket: reply.suggestTicket, ticketSubject: reply.ticketSubject, sample: reply.modelId === 'fake',
      }]);
    } catch (error) {
      this.problem.set(errorMessage(error));
    } finally {
      this.busy.set(false);
    }
  }

  /** Opens the new request form with the conversation as its message. The customer can edit both before sending. */
  protected openTicket(turn: Turn): void {
    const transcript = this.turns().map((t) => `${t.fromCustomer ? 'Me' : 'Assistant'}: ${t.text}`).join('\n\n');
    const subject = turn.ticketSubject ?? this.turns().find((t) => t.fromCustomer)?.text.slice(0, 100) ?? '';
    this.open.set(false);
    void this.router.navigate(['/app/tickets/new'], {
      state: { subject, description: `${transcript}\n\n(Conversation with the BankAssist assistant)`.slice(0, 4000) },
    });
  }
}
