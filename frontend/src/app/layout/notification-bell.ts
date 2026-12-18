import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { MatBadge } from '@angular/material/badge';
import { MatButtonModule } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { Router, RouterLink } from '@angular/router';
import { AppNotification } from '../core/models';
import { NotificationService } from '../core/notification.service';
import { ToastService } from '../core/toast.service';

@Component({
  selector: 'app-notification-bell',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, MatBadge, MatButtonModule, MatIcon, MatMenuModule, RouterLink],
  template: `
    <button matIconButton type="button" [matMenuTriggerFor]="menu" (menuOpened)="notifications.refresh()"
            [attr.aria-label]="'Notifications, ' + notifications.unread() + ' unread'">
      <mat-icon [matBadge]="notifications.unread()" [matBadgeHidden]="notifications.unread() === 0" matBadgeColor="warn" matBadgeSize="small" aria-hidden="false">notifications</mat-icon>
    </button>
    <mat-menu #menu="matMenu" xPosition="before" class="notification-menu">
      @if (notifications.latest.hasValue()) {
        @for (item of notifications.latest.value().items; track item.id) {
          <button mat-menu-item type="button" (click)="open(item)">
            <span class="item" [class.unread]="!item.isRead">
              <strong>{{ item.title }}</strong><span class="small">{{ item.message }}</span><span class="muted small">{{ item.createdAt | date: 'd MMM, h:mm a' }}</span>
            </span>
          </button>
        } @empty { <p class="none muted">No notifications yet.</p> }
      }
      <a mat-menu-item routerLink="/notifications">See all notifications</a>
    </mat-menu>
  `,
  styles: `
    .item { display: grid; padding: 8px 0 8px 12px; line-height: 1.35; white-space: normal; border-left: 3px solid transparent; }
    .item.unread { border-left-color: var(--accent); }
    .item:not(.unread) strong { font-weight: 500; }
    .none { padding: 12px 16px; }
  `,
})
export class NotificationBell {
  protected readonly notifications = inject(NotificationService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);

  protected async open(item: AppNotification): Promise<void> {
    if (item.link) void this.router.navigateByUrl(item.link);
    await this.notifications.markRead(item).catch((error) => this.toast.error(error));
  }
}
