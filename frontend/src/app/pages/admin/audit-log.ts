import { DatePipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatInput } from '@angular/material/input';
import { MatMenuModule } from '@angular/material/menu';
import { MatPaginator } from '@angular/material/paginator';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { ApiService } from '../../core/api.service';
import { latest, withoutBlanks } from '../../core/latest';
import { AuditEntry, Paged } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { Empty } from '../../shared/empty';
import { LoadState } from '../../shared/load-state';

const START = { page: 1, search: '', action: '', from: '', to: '' };

/** 'auth.password_reset' becomes 'Password reset'. */
export const actionLabel = (action: string) => {
  const words = action.split('.')[1]?.replaceAll('_', ' ') ?? action;
  return words.startsWith('ai ') ? `AI ${words.slice(3)}` : words.charAt(0).toUpperCase() + words.slice(1);
};
const AREAS: Record<string, string> = {
  auth: 'Sign-in and security', user: 'Users', application: 'Applications', document: 'Documents',
  ticket: 'Tickets', product: 'Products', data: 'Data', settings: 'Settings',
};

/** A yyyy-mm-dd day from a date input, as the instant this device's midnight falls on. */
const startOf = (day: string, plusDays = 0) => {
  const date = new Date(`${day}T00:00:00`);
  date.setDate(date.getDate() + plusDays);
  return date.toISOString();
};

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, Empty, LoadState, MatButton, MatFormFieldModule, MatIcon, MatInput, MatMenuModule, MatPaginator, MatSelectModule, MatTableModule],
  template: `
    <div class="page">
      <div class="row">
        <div class="grow"><h1>Audit log</h1><p class="muted">Who did what, and when. Entries cannot be edited or deleted.</p></div>
        <button matButton="outlined" type="button" [matMenuTriggerFor]="exportMenu" [disabled]="exporting()">
          <mat-icon>download</mat-icon>{{ exporting() ? 'Preparing…' : 'Export CSV' }}</button>
        <mat-menu #exportMenu="matMenu" xPosition="before">
          <button mat-menu-item type="button" (click)="export('audit.csv', true)"><mat-icon>history</mat-icon>This audit log, as filtered</button>
          <button mat-menu-item type="button" (click)="export('applications.csv')"><mat-icon>description</mat-icon>Applications</button>
          <button mat-menu-item type="button" (click)="export('tickets.csv')"><mat-icon>forum</mat-icon>Support tickets</button>
          <p class="menu-note muted small">Exports cover the dates chosen below, or everything if none are.</p>
        </mat-menu>
      </div>

      <div class="panel flush">
        <div class="filters">
          <mat-form-field subscriptSizing="dynamic"><mat-label>Search person or summary</mat-label>
            <input matInput type="search" maxlength="100" #box (keydown.enter)="filter({ search: box.value.trim() })" (change)="filter({ search: box.value.trim() })"></mat-form-field>
          <mat-form-field subscriptSizing="dynamic"><mat-label>Action</mat-label>
            <mat-select [value]="query().action" (selectionChange)="filter({ action: $event.value })">
              <mat-option value="">All actions</mat-option>
              @for (group of actionGroups(); track group.area) {
                <mat-optgroup [label]="group.area">
                  @for (action of group.actions; track action) { <mat-option [value]="action">{{ label(action) }}</mat-option> }
                </mat-optgroup>
              }
            </mat-select></mat-form-field>
          <mat-form-field subscriptSizing="dynamic" class="date"><mat-label>From</mat-label>
            <input matInput type="date" [value]="query().from" [max]="query().to || null" (change)="filter({ from: $any($event.target).value })"></mat-form-field>
          <mat-form-field subscriptSizing="dynamic" class="date"><mat-label>To</mat-label>
            <input matInput type="date" [value]="query().to" [min]="query().from || null" (change)="filter({ to: $any($event.target).value })"></mat-form-field>
        </div>
        <app-load-state class="pad" [of]="resource" />
        @if (data(); as data) {
          @if (data.totalCount === 0) { <app-empty icon="manage_search" title="No entries found">Change the filters to see more.</app-empty> } @else {
            <div class="table-wrap"><table mat-table [dataSource]="data.items">
              <ng-container matColumnDef="at"><th mat-header-cell *matHeaderCellDef>When</th>
                <td mat-cell *matCellDef="let item" class="nowrap">{{ item.at | date: 'd MMM y' }}<div class="muted small">{{ item.at | date: 'h:mm:ss a' }}</div></td></ng-container>
              <ng-container matColumnDef="who"><th mat-header-cell *matHeaderCellDef>Who</th>
                <td mat-cell *matCellDef="let item"><strong>{{ item.actorName }}</strong>@if (item.ipAddress) {<div class="muted small mono">{{ item.ipAddress }}</div>}</td></ng-container>
              <ng-container matColumnDef="action"><th mat-header-cell *matHeaderCellDef>Action</th>
                <td mat-cell *matCellDef="let item"><span class="action" [class.alert]="item.action === 'auth.sign_in_failed'">{{ label(item.action) }}</span></td></ng-container>
              <ng-container matColumnDef="summary"><th mat-header-cell *matHeaderCellDef>Details</th>
                <td mat-cell *matCellDef="let item" class="summary">{{ item.summary }}</td></ng-container>
              <tr mat-header-row *matHeaderRowDef="columns"></tr><tr mat-row *matRowDef="let row; columns: columns"></tr>
            </table></div>
            <mat-paginator [length]="data.totalCount" [pageIndex]="query().page - 1" [pageSize]="data.pageSize" hidePageSize (page)="filter({ page: $event.pageIndex + 1 })" />
          }
        }
      </div>
    </div>
  `,
  styles: `
    .grow { flex: 1; }
    .pad { padding: 12px 16px 0; }
    .date { max-width: 180px !important; }
    .nowrap { white-space: nowrap; }
    .summary { min-width: 260px; overflow-wrap: anywhere; }
    .action { display: inline-block; padding: 2px 10px; border-radius: 999px; background: var(--chip); color: var(--chip-text); font-size: .82rem; font-weight: 550; white-space: nowrap; }
    .action.alert { background: var(--bad-bg); color: var(--bad); }
    .menu-note { margin: 4px 16px 8px; max-width: 240px; }
  `,
})
export class AuditLog {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  protected readonly columns = ['at', 'who', 'action', 'summary'];
  protected readonly label = actionLabel;
  protected readonly query = signal(START);
  protected readonly resource = httpResource<Paged<AuditEntry>>(() => ({ url: '/api/v1/audit', params: this.params(true) }));
  protected readonly data = latest(this.resource);
  private readonly actions = httpResource<string[]>(() => '/api/v1/audit/actions');
  protected readonly actionGroups = computed(() => {
    const groups = new Map<string, string[]>();
    for (const action of this.actions.hasValue() ? this.actions.value() : []) {
      const area = AREAS[action.split('.')[0]] ?? 'Other';
      groups.set(area, [...(groups.get(area) ?? []), action]);
    }
    return [...groups].map(([area, actions]) => ({ area, actions }));
  });
  protected readonly exporting = signal(false);

  protected filter = (change: Partial<typeof START>) => this.query.update((query) => ({ ...query, page: 1, ...change }));

  protected async export(file: string, withFilters = false): Promise<void> {
    this.exporting.set(true);
    try {
      const params = this.params(withFilters);
      delete params['page'];
      await this.api.download(`exports/${file}`, params);
      this.resource.reload(); // The export is itself an audit entry.
    } catch (error) {
      this.toast.error(error);
    } finally {
      this.exporting.set(false);
    }
  }

  /** The dates as instants: from the start of the first day to the end of the last one. */
  private params(withFilters: boolean): Record<string, string> {
    const { page, search, action, from, to } = this.query();
    return withoutBlanks({
      ...(withFilters ? { page, search, action } : {}),
      from: from ? startOf(from) : '',
      to: to ? startOf(to, 1) : '',
    }) as Record<string, string>;
  }
}
