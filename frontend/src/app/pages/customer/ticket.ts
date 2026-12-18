import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatButton } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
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
  imports: [Badge, Conversation, LoadState, MatButton, MatFormFieldModule, MatInput, ReactiveFormsModule, RouterLink],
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
      }
    </div>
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
