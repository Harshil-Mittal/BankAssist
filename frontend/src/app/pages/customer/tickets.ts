import { DatePipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, signal } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { MatPaginator } from '@angular/material/paginator';
import { MatTableModule } from '@angular/material/table';
import { RouterLink } from '@angular/router';
import { latest } from '../../core/latest';
import { Paged, TicketListItem } from '../../core/models';
import { Badge } from '../../shared/badge';
import { Empty } from '../../shared/empty';
import { LoadState } from '../../shared/load-state';

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Badge, DatePipe, Empty, LoadState, MatButton, MatPaginator, MatTableModule, RouterLink],
  template: `
    <div class="page">
      <div class="row"><h1>Support</h1><span class="spacer"></span><a matButton="filled" routerLink="/app/tickets/new">New request</a></div>
      <app-load-state [of]="resource" />
      @if (data(); as data) {
        <div class="panel flush">
          @if (data.totalCount === 0) {
            <app-empty icon="support_agent" title="No support requests">Send us a message and our team will reply here.</app-empty>
          } @else {
            <div class="table-wrap"><table mat-table [dataSource]="data.items">
              <ng-container matColumnDef="subject"><th mat-header-cell *matHeaderCellDef>Subject</th>
                <td mat-cell *matCellDef="let item"><a class="row-link" [routerLink]="[item.id]">{{ item.subject }}</a><div class="muted small">{{ item.reference }}</div></td></ng-container>
              <ng-container matColumnDef="updated"><th mat-header-cell *matHeaderCellDef>Last update</th>
                <td mat-cell *matCellDef="let item">{{ item.updatedAt | date: 'd MMM, h:mm a' }}</td></ng-container>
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
export class Tickets {
  protected readonly columns = ['subject', 'updated', 'status'];
  protected readonly page = signal(0);
  protected readonly resource = httpResource<Paged<TicketListItem>>(() => `/api/v1/tickets/mine?page=${this.page() + 1}&pageSize=10`);
  protected readonly data = latest(this.resource);
}
