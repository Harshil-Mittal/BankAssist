import { DatePipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { MatPaginator } from '@angular/material/paginator';
import { Router } from '@angular/router';
import { latest } from '../core/latest';
import { AppNotification, Paged } from '../core/models';
import { NotificationService } from '../core/notification.service';
import { ToastService } from '../core/toast.service';
import { Empty } from '../shared/empty';
import { LoadState } from '../shared/load-state';

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, Empty, LoadState, MatButton, MatPaginator],
  template: `
    <div class="page narrow">
      <div class="row"><h1>Notifications</h1><span class="spacer"></span>
        @if (service.unread() > 0) { <button matButton type="button" (click)="readAll()">Mark all as read</button> }
      </div>
      <app-load-state [of]="resource" />
      @if (data(); as data) {
        <div class="panel flush">
          @for (item of data.items; track item.id) {
            <button type="button" class="item" [class.unread]="!item.isRead" (click)="open(item)">
              <strong>{{ item.title }}</strong>@if (!item.isRead) { <span class="visually-hidden">Unread</span> }
              <span>{{ item.message }}</span>
              <span class="muted small">{{ item.createdAt | date: 'd MMM y, h:mm a' }}</span>
            </button>
          } @empty { <app-empty icon="notifications_none" title="Nothing here yet">We will tell you here when something changes.</app-empty> }
          @if (data.totalCount > data.pageSize) {
            <mat-paginator [length]="data.totalCount" [pageIndex]="page()" [pageSize]="data.pageSize" hidePageSize (page)="page.set($event.pageIndex)" />
          }
        </div>
      }
    </div>
  `,
  styles: `
    .item { display: grid; gap: 2px; width: 100%; text-align: left; font: inherit; color: inherit; background: none; border: 0; border-left: 4px solid transparent; border-bottom: 1px solid var(--line); padding: 14px 18px; cursor: pointer; }
    .item:hover { background: var(--surface-2); }
    .item.unread { border-left-color: var(--accent); background: var(--accent-soft); }
    .item:not(.unread) strong { font-weight: 500; }
  `,
})
export class Notifications {
  protected readonly service = inject(NotificationService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);
  protected readonly page = signal(0);
  protected readonly resource = httpResource<Paged<AppNotification>>(() => `/api/v1/notifications?page=${this.page() + 1}&pageSize=15`);
  protected readonly data = latest(this.resource);

  protected async open(item: AppNotification): Promise<void> {
    try {
      await this.service.markRead(item);
      if (item.link) await this.router.navigateByUrl(item.link);
      else this.resource.reload();
    } catch (error) {
      this.toast.error(error);
    }
  }

  protected async readAll(): Promise<void> {
    try {
      await this.service.markAllRead();
      this.resource.reload();
    } catch (error) {
      this.toast.error(error);
    }
  }
}
