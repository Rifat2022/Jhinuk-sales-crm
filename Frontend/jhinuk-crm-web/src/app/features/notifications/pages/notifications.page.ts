import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { ButtonModule } from 'primeng/button';
import { SelectButtonModule } from 'primeng/selectbutton';
import { NotificationBadge } from '../../../layout/notification-badge.service';
import { EmptyState } from '../../../shared/empty-state';
import { AgoPipe } from '../../../shared/pipes';
import { AppNotification, NOTIFICATION_ICONS } from '../models/notification.models';
import { NotificationService } from '../services/notification.service';

@Component({
  selector: 'app-notifications',
  imports: [FormsModule, ButtonModule, SelectButtonModule, EmptyState, AgoPipe],
  template: `
    <div class="page max-w-3xl">
      <div class="page-head">
        <p-selectbutton [options]="filters" [(ngModel)]="unreadOnly" optionLabel="label" optionValue="value" [allowEmpty]="false" (onChange)="load()" />
        <p-button label="Mark all read" icon="pi pi-check" [text]="true" (onClick)="markAll()" [disabled]="badge.unread() === 0" />
      </div>
      <div class="card !p-0">
        @for (n of items(); track n.id) {
          <button class="list-row w-full text-left" [class.bg-teal-50]="!n.readAt" (click)="open(n)">
            <span class="flex h-10 w-10 shrink-0 items-center justify-center rounded-full text-white" [style.background]="icons[n.type].color">
              <i [class]="icons[n.type].icon"></i></span>
            <span class="min-w-0 flex-1">
              <span class="block font-medium" [class.font-semibold]="!n.readAt">{{ n.title }}</span>
              @if (n.body) { <span class="muted block">{{ n.body }}</span> }
              <span class="text-xs text-slate-400">{{ n.createdAt | ago }}</span>
            </span>
            @if (!n.readAt) { <span class="h-2.5 w-2.5 shrink-0 rounded-full bg-teal-600"></span> }
          </button>
        } @empty {
          <app-empty icon="pi pi-bell" title="You're all caught up" />
        }
        @if (hasMore()) { <div class="p-3 text-center"><p-button label="Load more" [text]="true" (onClick)="load(true)" /></div> }
      </div>
    </div>
  `,
})
export class NotificationsPage implements OnInit {
  private readonly service = inject(NotificationService);
  private readonly router = inject(Router);
  protected readonly badge = inject(NotificationBadge);
  protected readonly icons = NOTIFICATION_ICONS;
  protected readonly filters = [{ label: 'All', value: false }, { label: 'Unread', value: true }];
  protected unreadOnly = false;
  protected readonly items = signal<AppNotification[]>([]);
  protected readonly hasMore = signal(false);
  private page = 1;

  ngOnInit(): void {
    this.load();
  }

  protected load(more = false): void {
    this.page = more ? this.page + 1 : 1;
    this.service.list(this.page, this.unreadOnly).subscribe((r) => {
      this.items.set(more ? [...this.items(), ...r.page.items] : r.page.items);
      this.hasMore.set(r.page.hasNext);
      this.badge.unread.set(r.unreadCount);
    });
  }

  protected open(n: AppNotification): void {
    if (!n.readAt) {
      this.service.markRead(n.id).subscribe(() => {
        this.items.update((list) => list.map((x) => (x.id === n.id ? { ...x, readAt: new Date().toISOString() } : x)));
        this.badge.refresh();
      });
    }
    if (n.link) void this.router.navigateByUrl(n.link);
  }

  protected markAll(): void {
    this.service.markAllRead().subscribe(() => this.load());
  }
}
