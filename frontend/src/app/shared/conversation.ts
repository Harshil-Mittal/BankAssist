import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { TicketDetail } from '../core/models';
import { Avatar } from './avatar';

/** The ticket's description followed by the replies. */
@Component({
  selector: 'app-conversation',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Avatar, DatePipe],
  template: `
    <article>
      <header><app-avatar [name]="ticket().customerName" /><strong>{{ ticket().customerName }}</strong> <time class="muted small">{{ ticket().createdAt | date: 'd MMM, h:mm a' }}</time></header>
      <p class="prewrap">{{ ticket().description }}</p>
    </article>
    @for (message of ticket().messages; track message.id) {
      <article [class.agent]="message.isFromAgent">
        <header>
          <app-avatar [class.dark]="message.isFromAgent" [name]="message.authorName" /><strong>{{ message.authorName }}</strong>
          @if (message.isFromAgent) { <span class="small team">Support team</span> }
          <time class="muted small">{{ message.createdAt | date: 'd MMM, h:mm a' }}</time>
        </header>
        <p class="prewrap">{{ message.body }}</p>
      </article>
    }
  `,
  styles: `
    :host { display: grid; border: 1px solid var(--line); border-radius: var(--radius); }
    article { padding: 14px 16px; border-top: 1px solid var(--line); }
    article:first-child { border-top: 0; }
    article.agent { background: var(--surface-2); box-shadow: inset 3px 0 0 var(--accent); }
    app-avatar { width: 28px; height: 28px; font-size: .68rem; align-self: center; }
    header { display: flex; flex-wrap: wrap; gap: 2px 10px; align-items: baseline; margin-bottom: 6px; }
    time { margin-left: auto; }
    .team { color: var(--accent); font-weight: 600; }
  `,
})
export class Conversation {
  readonly ticket = input.required<TicketDetail>();
}
