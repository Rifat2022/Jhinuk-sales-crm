import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../core/auth/auth.service';
import { Avatar } from '../shared/avatar';
import { MenuAccess } from './menu-access';

/** Phone "More" tab: Android launcher-style grid of every screen the user can open. */
@Component({
  selector: 'app-more',
  imports: [RouterLink, Avatar],
  template: `
    <div class="page">
      <a routerLink="/profile" class="card mb-4 flex items-center gap-3 active:bg-slate-50">
        <app-avatar [name]="auth.user()?.fullName" [url]="auth.user()?.avatarUrl" [size]="52" />
        <div class="min-w-0 flex-1">
          <div class="truncate font-semibold">{{ auth.user()?.fullName }}</div>
          <div class="muted truncate">{{ auth.user()?.email ?? auth.user()?.phoneNumber }}</div>
          <div class="mt-1 text-xs text-teal-700">Profile {{ auth.user()?.profileCompletion }}% complete</div>
        </div>
        <i class="pi pi-angle-right text-slate-400"></i>
      </a>

      @for (group of menu.groups(); track group.label) {
        <h2 class="mb-2 mt-5 px-1 text-xs font-semibold uppercase tracking-wider text-muted">{{ group.label }}</h2>
        <div class="grid grid-cols-4 gap-y-4 rounded-2xl bg-white p-3 shadow-sm">
          @for (item of group.items; track item.route) {
            <a [routerLink]="item.route" class="app-tile">
              <span class="app-tile-icon" [style.background]="item.color"><i [class]="item.icon"></i></span>
              <span class="leading-tight">{{ item.label }}</span>
            </a>
          }
        </div>
      }

      <button class="mt-6 flex w-full items-center justify-center gap-2 rounded-2xl bg-white p-4 font-medium text-red-600 shadow-sm active:bg-red-50" (click)="auth.logout()">
        <i class="pi pi-sign-out"></i> Sign out
      </button>
      <p class="mt-4 text-center text-xs text-muted">Jhinuk Business Suite · v1.0</p>
    </div>
  `,
})
export class MorePage {
  protected readonly auth = inject(AuthService);
  protected readonly menu = inject(MenuAccess);
}
