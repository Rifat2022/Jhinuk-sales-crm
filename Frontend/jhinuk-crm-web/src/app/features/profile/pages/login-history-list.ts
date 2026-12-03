import { DatePipe } from '@angular/common';
import { Component, input } from '@angular/core';
import { TagModule } from 'primeng/tag';
import { LoginHistory, deviceIcon } from '../models/profile.models';

/** Login attempts as a compact list (works on phones and desktops). */
@Component({
  selector: 'app-login-history-list',
  imports: [DatePipe, TagModule],
  template: `
    @for (h of items(); track h.id) {
      <div class="list-row">
        <i [class]="icon(h) + ' text-lg'" [class.text-teal-600]="h.succeeded" [class.text-red-500]="!h.succeeded"></i>
        <div class="min-w-0 flex-1">
          <div class="flex flex-wrap items-center gap-2 text-sm font-medium">
            @if (showUser()) { <span>{{ h.userName ?? h.login }}</span> }
            <p-tag [value]="h.succeeded ? 'Success' : (h.failureReason ?? 'Failed')" [severity]="h.succeeded ? 'success' : 'danger'" />
            <span class="text-xs text-muted">{{ h.method }}</span>
          </div>
          <div class="muted truncate text-xs">
            {{ h.deviceName ?? ((h.browser ?? '?') + ' / ' + (h.operatingSystem ?? h.platform)) }} · {{ h.ipAddress ?? '—' }}@if (h.location) { · {{ h.location }} }
          </div>
        </div>
        <div class="shrink-0 text-right text-xs text-muted">{{ h.createdAt | date: 'dd MMM, h:mm a' }}</div>
      </div>
    } @empty {
      <p class="muted p-4 text-center">No login activity.</p>
    }
  `,
})
export class LoginHistoryList {
  readonly items = input.required<LoginHistory[]>();
  readonly showUser = input(false);
  protected icon = (h: LoginHistory) => deviceIcon(h.platform, h.operatingSystem);
}
