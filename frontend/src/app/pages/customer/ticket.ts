import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatButton } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatInput } from '@angular/material/input';
import { RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { fieldError } from '../../core/errors';
import { latest } from '../../core/latest';
import { TicketDetail } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { notBlank } from '../../core/validators';
import { Badge } from '../../shared/badge';
import { Conversation } from '../../shared/conversation';
import { LoadState } from '../../shared/load-state';

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Badge, Conversation, LoadState, MatButton, MatFormFieldModule, MatIcon, MatInput, ReactiveFormsModule, RouterLink],
  template: `
    <div class="page narrow">
      <a class="back" routerLink="/app/tickets">All requests</a>
      <app-load-state [of]="resource" />
      @if (data(); as ticket) {
        <div>
          <div class="row"><h1>{{ ticket.subject }}</h1><app-badge [value]="ticket.status" /></div>
          <p class="muted">{{ ticket.reference }}@if (ticket.applicationId) {, about <a [routerLink]="['/app/applications', ticket.applicationId]">application {{ ticket.applicationReference }}</a>}</p>
        </div>
        <section class="panel stack">
          <app-conversation [ticket]="ticket" />
          <form class="stack" novalidate (submit)="$event.preventDefault(); send()">
            <mat-form-field><mat-label>{{ ticket.status === 'Resolved' ? 'Reply to reopen this request' : 'Your reply' }}</mat-label>
              <textarea matInput rows="4" [formControl]="reply" maxlength="4000"></textarea><mat-error>{{ error(reply) }}</mat-error></mat-form-field>
            <div class="row end"><button matButton="filled" type="submit" [disabled]="busy()">{{ busy() ? 'Sending…' : 'Send reply' }}</button></div>
          </form>
        </section>
        @if (ticket.status === 'Resolved') {
          <section class="panel stack" aria-labelledby="rate-heading">
            <div><h2 id="rate-heading">How did we do?</h2>
              @if (ticket.rating && !rating()) {
                <p class="muted">You rated this request {{ ticket.rating }} out of 5. Thank you.@if (ticket.ratingComment) { You said: “{{ ticket.ratingComment }}”}</p>
              } @else {
                <p class="muted">Your rating helps us improve. It goes to our support team, not to a public page.</p>
              }
            </div>
            @if (!ticket.rating || rating()) {
              <form class="stack" novalidate (submit)="$event.preventDefault(); rate()">
                <div class="stars" role="radiogroup" aria-label="Rating out of 5">
                  @for (star of [1, 2, 3, 4, 5]; track star) {
                    <button type="button" role="radio" [attr.aria-checked]="rating() === star" [attr.aria-label]="star + (star === 1 ? ' star' : ' stars') + ', ' + words[star - 1]"
                      [class.on]="star <= (hover() || rating())" (mouseenter)="hover.set(star)" (mouseleave)="hover.set(0)" (click)="rating.set(star)">
                      <mat-icon>{{ star <= (hover() || rating()) ? 'star' : 'star_border' }}</mat-icon>
                    </button>
                  }
                  <span class="muted small" aria-hidden="true">{{ words[(hover() || rating()) - 1] }}</span>
                </div>
                <mat-form-field subscriptSizing="dynamic"><mat-label>Anything to add? (optional)</mat-label>
                  <textarea matInput rows="2" maxlength="1000" [value]="comment()" (input)="comment.set($any($event.target).value)"></textarea></mat-form-field>
                <div class="row end">
                  @if (ticket.rating) { <button matButton type="button" (click)="rating.set(0)">Cancel</button> }
                  <button matButton="filled" type="submit" [disabled]="!rating() || rating() === ticket.rating && comment() === (ticket.ratingComment ?? '') || busy()">Send rating</button>
                </div>
              </form>
            } @else {
              <div class="row"><button matButton="outlined" type="button" (click)="edit(ticket)">Change rating</button></div>
            }
          </section>
        }
      }
    </div>
  `,
  styles: `
    h2 { margin-bottom: 4px; }
    .stars { display: flex; align-items: center; gap: 2px; }
    .stars button { border: 0; background: none; padding: 4px; border-radius: 6px; cursor: pointer; color: var(--line-strong); line-height: 0; }
    .stars button.on { color: #e3a008; }
    .stars button:focus-visible { outline: 2px solid var(--accent); }
    .stars mat-icon { font-size: 32px; width: 32px; height: 32px; }
    .stars span { margin-left: 10px; }
  `,
})
export class TicketPage {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);
  readonly id = input.required<string>();

  protected readonly resource = httpResource<TicketDetail>(() => `/api/v1/tickets/${this.id()}`);
  protected readonly data = latest(this.resource);
  protected readonly reply = new FormControl('', { nonNullable: true, validators: notBlank });
  protected readonly busy = signal(false);
  protected readonly error = fieldError;
  protected readonly rating = signal(0);
  protected readonly hover = signal(0);
  protected readonly comment = signal('');
  protected readonly words = ['Very poor', 'Poor', 'Okay', 'Good', 'Excellent'];

  protected edit(ticket: TicketDetail): void {
    this.rating.set(ticket.rating ?? 0);
    this.comment.set(ticket.ratingComment ?? '');
  }

  protected async rate(): Promise<void> {
    if (!this.rating() || this.busy()) return;
    this.busy.set(true);
    try {
      this.resource.set(await this.api.rateTicket(this.id(), this.rating(), this.comment().trim() || null));
      this.rating.set(0);
      this.toast.show('Thank you for your rating.');
    } catch (error) {
      this.toast.error(error);
    } finally {
      this.busy.set(false);
    }
  }

  protected async send(): Promise<void> {
    this.reply.markAsTouched();
    if (this.reply.invalid || this.busy()) return;
    this.busy.set(true);
    try {
      this.resource.set(await this.api.reply(this.id(), this.reply.value.trim()));
      this.reply.reset();
    } catch (error) {
      this.toast.error(error);
    } finally {
      this.busy.set(false);
    }
  }
}
