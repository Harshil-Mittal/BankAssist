import { CurrencyPipe, DatePipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, signal } from '@angular/core';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { MatPaginator } from '@angular/material/paginator';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { RouterLink } from '@angular/router';
import { latest, withoutBlanks } from '../../core/latest';
import { APPLICATION_STATUSES, ApplicationListItem, Paged, PRODUCT_TYPES } from '../../core/models';
import { Badge } from '../../shared/badge';
import { Empty } from '../../shared/empty';
import { LabelPipe } from '../../shared/label.pipe';
import { LoadState } from '../../shared/load-state';
import { Avatar } from '../../shared/avatar';
import { StatusTabs } from '../../shared/status-tabs';

const START = { page: 1, status: '', productType: '', search: '' };

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Avatar, Badge, CurrencyPipe, DatePipe, Empty, LabelPipe, LoadState, MatFormFieldModule, MatInput, MatPaginator, MatSelectModule, MatTableModule, RouterLink, StatusTabs],
  template: `
    <div class="page">
      <div><h1>Applications</h1><p class="muted">Oldest first, so nobody waits longer than they should.</p></div>
      <div class="panel flush">
        <app-status-tabs [statuses]="statuses" [counts]="counts()" [value]="query().status" (valueChange)="filter({ status: $event })" />
        <div class="filters">
          <mat-form-field subscriptSizing="dynamic"><mat-label>Search name or reference</mat-label>
            <input matInput type="search" maxlength="100" #box (keydown.enter)="filter({ search: box.value.trim() })" (change)="filter({ search: box.value.trim() })"></mat-form-field>
          <mat-form-field subscriptSizing="dynamic"><mat-label>Product</mat-label>
            <mat-select [value]="query().productType" (selectionChange)="filter({ productType: $event.value })">
              <mat-option value="">All</mat-option>@for (t of types; track t) { <mat-option [value]="t">{{ t | label }}</mat-option> }</mat-select></mat-form-field>
        </div>
        <app-load-state class="pad" [of]="resource" />
        @if (data(); as data) {
          @if (data.totalCount === 0) {
            <app-empty title="No applications found">Change the filters to see more.</app-empty>
          } @else {
            <div class="table-wrap"><table mat-table [dataSource]="data.items">
              <ng-container matColumnDef="customer"><th mat-header-cell *matHeaderCellDef>Customer</th>
                <td mat-cell *matCellDef="let item"><div class="who-cell"><app-avatar [name]="item.customerName" /><div><a class="row-link" [routerLink]="[item.id]">{{ item.customerName }}</a><div class="muted small">{{ item.reference }}</div></div></div></td></ng-container>
              <ng-container matColumnDef="product"><th mat-header-cell *matHeaderCellDef>Product</th><td mat-cell *matCellDef="let item">{{ item.productName }}</td></ng-container>
              <ng-container matColumnDef="amount"><th mat-header-cell *matHeaderCellDef>Amount</th>
                <td mat-cell *matCellDef="let item" class="mono">{{ item.requestedAmount | currency: 'INR' : 'symbol' : '1.0-0' }}</td></ng-container>
              <ng-container matColumnDef="applied"><th mat-header-cell *matHeaderCellDef>Applied</th><td mat-cell *matCellDef="let item">{{ item.createdAt | date: 'd MMM, h:mm a' }}</td></ng-container>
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
export class Queue {
  protected readonly columns = ['customer', 'product', 'amount', 'applied', 'status'];
  protected readonly statuses = APPLICATION_STATUSES;
  protected readonly types = PRODUCT_TYPES;

  protected readonly query = signal(START);
  protected readonly resource = httpResource<Paged<ApplicationListItem>>(() => ({ url: '/api/v1/applications', params: withoutBlanks(this.query()) }));
  protected readonly data = latest(this.resource);
  protected readonly counts = latest(httpResource<Record<string, number>>(() => {
    const { page, status, ...others } = this.query();
    return { url: '/api/v1/applications/counts', params: withoutBlanks(others) };
  }));

  /** Changing a filter goes back to the first page. */
  protected filter = (change: Partial<typeof START>) => this.query.update((query) => ({ ...query, page: 1, ...change }));
}
