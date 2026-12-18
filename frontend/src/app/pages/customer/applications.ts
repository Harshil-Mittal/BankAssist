import { CurrencyPipe, DatePipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, signal } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { MatPaginator } from '@angular/material/paginator';
import { MatTableModule } from '@angular/material/table';
import { RouterLink } from '@angular/router';
import { latest } from '../../core/latest';
import { ApplicationListItem, Paged } from '../../core/models';
import { Badge } from '../../shared/badge';
import { Empty } from '../../shared/empty';
import { LoadState } from '../../shared/load-state';

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Badge, CurrencyPipe, DatePipe, Empty, LoadState, MatButton, MatPaginator, MatTableModule, RouterLink],
  template: `
    <div class="page">
      <div class="row"><h1>My applications</h1><span class="spacer"></span><a matButton="filled" routerLink="/app/apply">Apply for a product</a></div>
      <app-load-state [of]="resource" />
      @if (data(); as data) {
        <div class="panel flush">
          @if (data.totalCount === 0) {
            <app-empty icon="description" title="No applications yet">When you apply for a product, you can follow it here.</app-empty>
          } @else {
            <div class="table-wrap"><table mat-table [dataSource]="data.items">
              <ng-container matColumnDef="product"><th mat-header-cell *matHeaderCellDef>Product</th>
                <td mat-cell *matCellDef="let item"><a class="row-link" [routerLink]="[item.id]">{{ item.productName }}</a><div class="muted small">{{ item.reference }}</div></td></ng-container>
              <ng-container matColumnDef="amount"><th mat-header-cell *matHeaderCellDef>Amount</th>
                <td mat-cell *matCellDef="let item" class="mono">{{ (item.requestedAmount | currency: 'INR' : 'symbol' : '1.0-0') ?? 'Not applicable' }}</td></ng-container>
              <ng-container matColumnDef="applied"><th mat-header-cell *matHeaderCellDef>Applied</th>
                <td mat-cell *matCellDef="let item">{{ item.createdAt | date: 'd MMM y' }}</td></ng-container>
              <ng-container matColumnDef="status"><th mat-header-cell *matHeaderCellDef>Status</th>
                <td mat-cell *matCellDef="let item"><app-badge [value]="item.status" /></td></ng-container>
              <tr mat-header-row *matHeaderRowDef="columns"></tr><tr mat-row *matRowDef="let row; columns: columns"></tr>
            </table></div>
            <mat-paginator [length]="data.totalCount" [pageIndex]="page()" [pageSize]="data.pageSize" hidePageSize (page)="page.set($event.pageIndex)" />
          }
        </div>
      }
    </div>
  `,
})
export class Applications {
  protected readonly columns = ['product', 'amount', 'applied', 'status'];
  protected readonly page = signal(0);
  protected readonly resource = httpResource<Paged<ApplicationListItem>>(() => `/api/v1/applications/mine?page=${this.page() + 1}&pageSize=10`);
  protected readonly data = latest(this.resource);
}
