import { DatePipe } from '@angular/common';
import { Component, input, output } from '@angular/core';
import { ButtonModule } from 'primeng/button';
import { TagModule } from 'primeng/tag';
import { AgoPipe } from '../../../shared/pipes';
import { Session, deviceIcon } from '../models/profile.models';

/** Signed-in devices; shared by the profile page and the admin user page. */
@Component({
  selector: 'app-session-list',
  imports: [DatePipe, ButtonModule, TagModule, AgoPipe],
  template: `
    @for (s of sessions(); track s.id) {
      <div class="list-row">
        <span class="flex h-11 w-11 shrink-0 items-center justify-center rounded-xl" [class.bg-teal-50]="s.isActive" [class.bg-slate-100]="!s.isActive">
          <i [class]="icon(s) + ' text-xl'" [class.text-teal-700]="s.isActive" [class.text-slate-400]="!s.isActive"></i>
        </span>
        <div class="min-w-0 flex-1">
          <div class="flex flex-wrap items-center gap-2 font-medium">
            {{ s.deviceName ?? ((s.browser ?? 'Unknown browser') + ' on ' + (s.operatingSystem ?? s.platform)) }}
            @if (s.isCurrent) { <p-tag value="This device" severity="success" /> }
            @if (!s.isActive) { <p-tag [value]="s.revokedReason ?? 'Ended'" severity="secondary" /> }
          </div>
          <div class="muted truncate">
            {{ s.platform }} · {{ s.loginMethod }} · {{ s.ipAddress ?? 'unknown IP' }}@if (s.location) { · {{ s.location }} }
          </div>
          <div class="text-xs text-slate-400">Signed in {{ s.createdAt | date: 'medium' }} · active {{ s.lastSeenAt | ago }}</div>
        </div>
        @if (s.isActive && canRevoke() && !s.isCurrent) {
          <p-button icon="pi pi-sign-out" [rounded]="true" [text]="true" severity="danger" ariaLabel="Sign out device" (onClick)="revoke.emit(s)" />
        }
      </div>
    } @empty {
      <p class="muted p-4 text-center">No sessions.</p>
    }
  `,
})
export class SessionList {
  readonly sessions = input.required<Session[]>();
  readonly canRevoke = input(true);
  readonly revoke = output<Session>();
  protected icon = (s: Session) => deviceIcon(s.platform, s.operatingSystem);
}
