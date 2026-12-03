import { Injectable, inject, signal } from '@angular/core';
import { ApiService } from '../core/api/api.service';

/** Unread notification count for the bell; refreshed on navigation and every minute while the app is open. */
@Injectable({ providedIn: 'root' })
export class NotificationBadge {
  private readonly api = inject(ApiService);
  readonly unread = signal(0);
  private timer: ReturnType<typeof setInterval> | null = null;

  start(): void {
    this.refresh();
    this.timer ??= setInterval(() => document.visibilityState === 'visible' && this.refresh(), 60_000);
  }

  stop(): void {
    if (this.timer) clearInterval(this.timer);
    this.timer = null;
  }

  refresh(): void {
    this.api.get<number>('notifications/unread-count').subscribe({ next: (n) => this.unread.set(n), error: () => undefined });
  }
}
