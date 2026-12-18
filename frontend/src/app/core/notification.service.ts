import { httpResource } from '@angular/common/http';
import { DestroyRef, Injectable, computed, inject } from '@angular/core';
import { ApiService } from './api.service';
import { AuthService } from './auth.service';
import { AppNotification, Paged } from './models';

const POLL_MS = 30_000;

/** The bell. It asks the API every 30 seconds while the tab is visible, which is enough for status updates. */
@Injectable({ providedIn: 'root' })
export class NotificationService {
  private readonly auth = inject(AuthService);
  private readonly api = inject(ApiService);

  private readonly count = httpResource<{ count: number }>(() => (this.auth.user() ? '/api/v1/notifications/unread-count' : undefined));
  readonly unread = computed(() => (this.count.hasValue() ? this.count.value().count : 0));
  readonly latest = httpResource<Paged<AppNotification>>(() => (this.auth.user() ? '/api/v1/notifications?pageSize=6' : undefined));

  constructor() {
    const timer = setInterval(() => {
      if (document.visibilityState === 'visible' && this.auth.user()) this.count.reload();
    }, POLL_MS);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }

  refresh(): void {
    this.count.reload();
    this.latest.reload();
  }

  async markRead(notification: AppNotification): Promise<void> {
    if (notification.isRead) return;
    await this.api.markRead(notification.id);
    this.refresh();
  }

  async markAllRead(): Promise<void> {
    await this.api.markAllRead();
    this.refresh();
  }
}
