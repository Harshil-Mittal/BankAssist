import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, ElementRef, inject, input, signal, viewChild } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatButton } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { fieldError } from '../../core/errors';
import { latest } from '../../core/latest';
import { AiInsight, TICKET_PRIORITIES, TICKET_STATUSES, TicketDetail, TicketPriority, TicketStatus } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { notBlank } from '../../core/validators';
import { Conversation } from '../../shared/conversation';
import { LabelPipe } from '../../shared/label.pipe';
import { LoadState } from '../../shared/load-state';
import { ask } from '../../shared/prompt-dialog';
import { AiPanel } from './ai-panel';

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AiPanel, Conversation, LabelPipe, LoadState, MatButton, MatFormFieldModule, MatInput, MatSelectModule, ReactiveFormsModule, RouterLink],
  template: `
    <div class="page">
      <a class="back" routerLink="/agent/tickets">All tickets</a>
      <app-load-state [of]="resource" />
      @if (data(); as ticket) {
        <div>
          <h1>{{ ticket.subject }}</h1>
          <p class="muted">{{ ticket.reference }} from {{ ticket.customerName }}. {{ ticket.assignedAgentName ? 'Assigned to ' + ticket.assignedAgentName : 'Unassigned: the first agent to reply takes it' }}.
            @if (ticket.applicationId) { <a [routerLink]="['/agent/applications', ticket.applicationId]">Application {{ ticket.applicationReference }}</a> }</p>
          @if (ticket.rating) {
            <p class="rated"><span class="stars" role="img" [attr.aria-label]="ticket.rating + ' out of 5'">{{ '★'.repeat(ticket.rating) }}<span class="off">{{ '★'.repeat(5 - ticket.rating) }}</span></span>
              Customer rating@if (ticket.ratingComment) {: “{{ ticket.ratingComment }}”}</p>
          }
        </div>
        <div class="split">
          <section class="panel stack">
            <div class="row">
              <mat-form-field subscriptSizing="dynamic"><mat-label>Status</mat-label>
                <mat-select [value]="ticket.status" [disabled]="busy()" (selectionChange)="update($event.value, ticket.priority)">@for (s of statuses; track s) { <mat-option [value]="s">{{ s | label }}</mat-option> }</mat-select></mat-form-field>
              <mat-form-field subscriptSizing="dynamic"><mat-label>Priority</mat-label>
                <mat-select [value]="ticket.priority" [disabled]="busy()" (selectionChange)="update(ticket.status, $event.value)">@for (p of priorities; track p) { <mat-option [value]="p">{{ p }}</mat-option> }</mat-select></mat-form-field>
            </div>
            <app-conversation [ticket]="ticket" />
            @if (ticket.status === 'Resolved') {
              <p class="notice good">This ticket is resolved. Change the status to reply again.</p>
            } @else {
              <form class="stack" novalidate (submit)="$event.preventDefault(); send()">
                <mat-form-field><mat-label>Reply to {{ ticket.customerName }}</mat-label>
                  <textarea #box matInput rows="7" [formControl]="reply" maxlength="4000"></textarea><mat-error>{{ error(reply) }}</mat-error></mat-form-field>
                <div class="row end"><button matButton="filled" type="submit" [disabled]="busy()">{{ busy() ? 'Sending…' : 'Send reply' }}</button></div>
              </form>
            }
          </section>
          <app-ai-panel [ticketId]="ticket.id" [insight]="ticket.latestInsight" (analysed)="showInsight($event)" (useReply)="fillReply($event)" />
        </div>
      }
    </div>
  `,
  styles: `
    .rated { display: flex; flex-wrap: wrap; gap: 4px 8px; align-items: baseline; margin-top: 6px; color: var(--text-2); }
    .rated .stars { color: #e3a008; letter-spacing: 1px; }
    .rated .off { color: var(--line-strong); }
  `,
})
export class TicketWorkspace {
  private readonly api = inject(ApiService);
  private readonly dialog = inject(MatDialog);
  private readonly toast = inject(ToastService);
  readonly id = input.required<string>();
  private readonly box = viewChild<ElementRef<HTMLTextAreaElement>>('box');

  protected readonly resource = httpResource<TicketDetail>(() => `/api/v1/tickets/${this.id()}`);
  protected readonly data = latest(this.resource);
  protected readonly reply = new FormControl('', { nonNullable: true, validators: notBlank });
  protected readonly busy = signal(false);
  protected readonly statuses = TICKET_STATUSES;
  protected readonly priorities = TICKET_PRIORITIES;
  protected readonly error = fieldError;

  protected async send(): Promise<void> {
    this.reply.markAsTouched();
    if (this.reply.invalid) return;
    if (await this.run(() => this.api.reply(this.id(), this.reply.value.trim()))) {
      this.reply.reset();
      this.toast.show('Reply sent.');
    }
  }

  protected update = (status: TicketStatus, priority: TicketPriority) => this.run(() => this.api.updateTicket(this.id(), status, priority));

  protected showInsight(insight: AiInsight): void {
    this.resource.update((ticket) => ticket && { ...ticket, latestInsight: insight });
  }

  /** Copies the suggestion into the reply box. It is never sent from here. */
  protected async fillReply(text: string): Promise<void> {
    const overwrites = this.reply.value.trim() !== '' && this.reply.value.trim() !== text;
    if (overwrites && (await ask(this.dialog, { title: 'Replace your reply?', message: 'The reply box already has text.', confirm: 'Replace' })) === null) return;
    this.reply.setValue(text);
    this.box()?.nativeElement.focus();
  }

  private async run(action: () => Promise<TicketDetail>): Promise<boolean> {
    if (this.busy()) return false;
    this.busy.set(true);
    try {
      this.resource.set(await action());
      return true;
    } catch (error) {
      this.toast.error(error);
      this.resource.reload();
      return false;
    } finally {
      this.busy.set(false);
    }
  }
}
