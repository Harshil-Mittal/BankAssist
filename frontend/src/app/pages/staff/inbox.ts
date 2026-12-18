import { DatePipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, signal } from '@angular/core';
import { MatCheckbox } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { MatPaginator } from '@angular/material/paginator';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { RouterLink } from '@angular/router';
import { latest, withoutBlanks } from '../../core/latest';
import { Paged, TICKET_PRIORITIES, TICKET_STATUSES, TicketListItem } from '../../core/models';
import { Badge } from '../../shared/badge';
import { Empty } from '../../shared/empty';
import { LoadState } from '../../shared/load-state';
import { Avatar } from '../../shared/avatar';
import { StatusTabs } from '../../shared/status-tabs';

const START = { page: 1, status: '', priority: '', assignedToMe: false, search: '' };

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Avatar, Badge, DatePipe, Empty, LoadState, MatCheckbox, MatFormFieldModule, MatInput, MatPaginator, MatSelectModule, MatTableModule, RouterLink, StatusTabs],
  template: `
    <div class="page">
      <div><h1>Tickets</h1><p class="muted">Open a ticket to get an AI summary and a draft reply.</p></div>
      <div class="panel flush">
        <app-status-tabs [statuses]="statuses" [counts]="counts()" [value]="query().status" (valueChange)="filter({ status: $event })" />
        <div class="filters">
          <mat-form-field subscriptSizing="dynamic"><mat-label>Search</mat-label>
            <input matInput type="search" maxlength="100" #box (keydown.enter)="filter({ search: box.value.trim() })" (change)="filter({ search: box.value.trim() })"></mat-form-field>
          <mat-form-field subscriptSizing="dynamic"><mat-label>Priority</mat-label>
            <mat-select [value]="query().priority" (selectionChange)="filter({ priority: $event.value })">
              <mat-option value="">All</mat-option>@for (p of priorities; track p) { <mat-option [value]="p">{{ p }}</mat-option> }</mat-select></mat-form-field>
          <mat-checkbox [checked]="query().assignedToMe" (change)="filter({ assignedToMe: $event.checked })">Assigned to me</mat-checkbox>
        </div>
        <app-load-state class="pad" [of]="resource" />
        @if (data(); as data) {
          @if (data.totalCount === 0) {
            <app-empty title="No tickets found">Change the filters to see more.</app-empty>
          } @else {
            <div class="table-wrap"><table mat-table [dataSource]="data.items">
              <ng-container matColumnDef="subject"><th mat-header-cell *matHeaderCellDef>Subject</th>
                <td mat-cell *matCellDef="let item"><a class="row-link" [routerLink]="[item.id]">{{ item.subject }}</a><div class="muted small">{{ item.reference }}</div></td></ng-container>
              <ng-container matColumnDef="customer"><th mat-header-cell *matHeaderCellDef>Customer</th><td mat-cell *matCellDef="let item"><div class="who-cell"><app-avatar [name]="item.customerName" />{{ item.customerName }}</div></td></ng-container>
              <ng-container matColumnDef="priority"><th mat-header-cell *matHeaderCellDef>Priority</th><td mat-cell *matCellDef="let item"><app-badge [value]="item.priority" /></td></ng-container>
              <ng-container matColumnDef="agent"><th mat-header-cell *matHeaderCellDef>Agent</th><td mat-cell *matCellDef="let item">{{ item.assignedAgentName ?? 'Unassigned' }}</td></ng-container>
              <ng-container matColumnDef="updated"><th mat-header-cell *matHeaderCellDef>Last update</th><td mat-cell *matCellDef="let item">{{ item.updatedAt | date: 'd MMM, h:mm a' }}</td></ng-container>
              <ng-container matColumnDef="status"><th mat-header-cell *matHeaderCellDef>Status</th><td mat-cell *matCellDef="let item"><app-badge [value]="item.status" /></td></ng-container>
              <tr mat-header-row *matHeaderRowDef="columns"></tr><tr mat-row *matRowDef="let row; columns: columns"></tr>
            </table></div>
            <mat-paginator [length]="data.totalCount" [pageIndex]="query().page - 1" [pageSize]="data.pageSize" hidePageSize (page)="filter({ page: $event.pageIndex + 1 })" />
          }
        }
      </div>
    </div>
  `,
  styles: `.pad { padding: 12px 16px 0; }`,
})
export class Inbox {
  protected readonly columns = ['subject', 'customer', 'priority', 'agent', 'updated', 'status'];
  protected readonly statuses = TICKET_STATUSES;
  protected readonly priorities = TICKET_PRIORITIES;

  protected readonly query = signal(START);
  protected readonly resource = httpResource<Paged<TicketListItem>>(() => ({ url: '/api/v1/tickets', params: withoutBlanks(this.query()) }));
  protected readonly data = latest(this.resource);
  protected readonly counts = latest(httpResource<Record<string, number>>(() => {
    const { page, status, ...others } = this.query();
    return { url: '/api/v1/tickets/counts', params: withoutBlanks(others) };
  }));

  protected filter = (change: Partial<typeof START>) => this.query.update((query) => ({ ...query, page: 1, ...change }));
}
