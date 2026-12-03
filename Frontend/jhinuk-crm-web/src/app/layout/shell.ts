import { Location } from '@angular/common';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { MenuItem as PrimeMenuItem } from 'primeng/api';
import { BadgeModule } from 'primeng/badge';
import { ButtonModule } from 'primeng/button';
import { MenuModule } from 'primeng/menu';
import { OverlayBadgeModule } from 'primeng/overlaybadge';
import { TooltipModule } from 'primeng/tooltip';
import { filter } from 'rxjs';
import { AuthService } from '../core/auth/auth.service';
import { LayoutService } from '../core/layout/layout.service';
import { Avatar } from '../shared/avatar';
import { MenuAccess } from './menu-access';
import { NotificationBadge } from './notification-badge.service';

/**
 * Signed-in frame. Desktop: collapsible left sidebar + top bar. Phone: Android-style app bar on top and a bottom
 * navigation bar with the main CRM screens and "More" (launcher grid with everything else).
 */
@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, ButtonModule, MenuModule, BadgeModule, OverlayBadgeModule, TooltipModule, Avatar],
  template: `
    @if (layout.isMobile()) {
      <!-- Phone layout -->
      <div class="flex min-h-dvh flex-col">
        <header class="safe-top sticky top-0 z-30 bg-teal-700 text-white shadow-md">
          <div class="flex h-14 items-center gap-2 px-2">
            @if (showBack()) {
              <button class="flex h-10 w-10 items-center justify-center rounded-full active:bg-white/20" (click)="back()" aria-label="Back">
                <i class="pi pi-arrow-left text-lg"></i>
              </button>
            } @else {
              <span class="ml-2 flex h-8 w-8 items-center justify-center rounded-lg bg-white/15 font-bold">J</span>
            }
            <h1 class="flex-1 truncate px-1 text-lg font-semibold">{{ title() }}</h1>
            <a routerLink="/notifications" class="relative flex h-10 w-10 items-center justify-center rounded-full active:bg-white/20" aria-label="Notifications">
              <i class="pi pi-bell text-lg"></i>
              @if (badge.unread() > 0) {
                <span class="absolute right-1.5 top-1.5 min-w-4 rounded-full bg-red-500 px-1 text-center text-[10px] font-bold leading-4">{{ badge.unread() > 99 ? '99+' : badge.unread() }}</span>
              }
            </a>
            <a routerLink="/profile" class="p-1" aria-label="Profile">
              <app-avatar [name]="auth.user()?.fullName" [url]="auth.user()?.avatarUrl" [size]="32" />
            </a>
          </div>
        </header>

        <main class="flex-1 pb-20">
          <router-outlet />
        </main>

        <nav class="safe-bottom fixed inset-x-0 bottom-0 z-30 border-t border-line bg-white shadow-[0_-2px_12px_rgba(0,0,0,0.06)]">
          <div class="flex h-16 items-stretch">
            @for (item of menu.bottomNav(); track item.route) {
              <a [routerLink]="item.route" routerLinkActive #rla="routerLinkActive" class="flex flex-1 flex-col items-center justify-center gap-1 text-[11px]"
                 [class.text-teal-700]="rla.isActive" [class.text-slate-500]="!rla.isActive">
                <span class="flex h-8 w-14 items-center justify-center rounded-full transition" [class.bg-teal-100]="rla.isActive">
                  <i [class]="item.icon + ' text-lg'"></i>
                </span>
                <span [class.font-semibold]="rla.isActive">{{ item.label }}</span>
              </a>
            }
            <a routerLink="/more" routerLinkActive #more="routerLinkActive" class="flex flex-1 flex-col items-center justify-center gap-1 text-[11px]"
               [class.text-teal-700]="more.isActive" [class.text-slate-500]="!more.isActive">
              <span class="flex h-8 w-14 items-center justify-center rounded-full transition" [class.bg-teal-100]="more.isActive">
                <i class="pi pi-th-large text-lg"></i>
              </span>
              <span [class.font-semibold]="more.isActive">More</span>
            </a>
          </div>
        </nav>
      </div>
    } @else {
      <!-- Desktop layout -->
      <div class="flex min-h-dvh">
        <aside class="sticky top-0 flex h-dvh shrink-0 flex-col bg-slate-900 text-slate-300 transition-all duration-200"
               [style.width.px]="layout.sidebarCollapsed() ? 72 : 256">
          <div class="flex h-16 items-center gap-3 border-b border-white/10 px-4">
            <span class="flex h-9 w-9 shrink-0 items-center justify-center rounded-xl bg-teal-500 text-lg font-bold text-white">J</span>
            @if (!layout.sidebarCollapsed()) {
              <div class="leading-tight"><div class="font-bold text-white">Jhinuk</div><div class="text-xs text-slate-400">Business Suite</div></div>
            }
          </div>
          <nav class="flex-1 overflow-y-auto px-3 py-4">
            @for (group of menu.groups(); track group.label) {
              @if (!layout.sidebarCollapsed()) {
                <div class="mb-2 mt-4 px-3 text-[11px] font-semibold uppercase tracking-wider text-slate-500 first:mt-0">{{ group.label }}</div>
              } @else { <div class="my-3 border-t border-white/10 first:hidden"></div> }
              @for (item of group.items; track item.route) {
                <a [routerLink]="item.route" routerLinkActive="!bg-teal-600 !text-white" [pTooltip]="layout.sidebarCollapsed() ? item.label : undefined" tooltipPosition="right"
                   class="mb-1 flex items-center gap-3 rounded-lg px-3 py-2.5 text-sm hover:bg-white/10 hover:text-white">
                  <i [class]="item.icon + ' text-base'"></i>
                  @if (!layout.sidebarCollapsed()) { <span>{{ item.label }}</span> }
                </a>
              }
            }
          </nav>
          <button class="flex h-12 items-center justify-center border-t border-white/10 hover:bg-white/5" (click)="layout.toggleSidebar()" aria-label="Collapse menu">
            <i class="pi" [class.pi-angle-double-left]="!layout.sidebarCollapsed()" [class.pi-angle-double-right]="layout.sidebarCollapsed()"></i>
          </button>
        </aside>

        <div class="flex min-w-0 flex-1 flex-col">
          <header class="sticky top-0 z-20 flex h-16 items-center gap-3 border-b border-line bg-white/90 px-6 backdrop-blur">
            <h1 class="flex-1 truncate text-lg font-semibold">{{ title() }}</h1>
            <a routerLink="/notifications" class="relative flex h-10 w-10 items-center justify-center rounded-full hover:bg-slate-100" aria-label="Notifications">
              <i class="pi pi-bell text-lg text-slate-600"></i>
              @if (badge.unread() > 0) {
                <span class="absolute right-1 top-1 min-w-4 rounded-full bg-red-500 px-1 text-center text-[10px] font-bold leading-4 text-white">{{ badge.unread() > 99 ? '99+' : badge.unread() }}</span>
              }
            </a>
            <button class="flex items-center gap-2 rounded-full py-1 pl-1 pr-3 hover:bg-slate-100" (click)="userMenu.toggle($event)">
              <app-avatar [name]="auth.user()?.fullName" [url]="auth.user()?.avatarUrl" [size]="34" />
              <span class="text-left leading-tight">
                <span class="block text-sm font-medium">{{ auth.user()?.fullName }}</span>
                <span class="block text-xs text-muted">{{ auth.user()?.roles?.join(', ') }}</span>
              </span>
              <i class="pi pi-angle-down text-xs text-slate-400"></i>
            </button>
            <p-menu #userMenu [model]="userItems" [popup]="true" appendTo="body" />
          </header>
          <main class="flex-1"><router-outlet /></main>
        </div>
      </div>
    }
  `,
})
export class Shell {
  protected readonly auth = inject(AuthService);
  protected readonly layout = inject(LayoutService);
  protected readonly menu = inject(MenuAccess);
  protected readonly badge = inject(NotificationBadge);
  private readonly router = inject(Router);
  private readonly location = inject(Location);

  protected readonly title = signal('Jhinuk CRM');
  protected readonly showBack = signal(false);

  protected readonly userItems: PrimeMenuItem[] = [
    { label: 'My profile', icon: 'pi pi-user', command: () => this.router.navigateByUrl('/profile') },
    { label: 'Notifications', icon: 'pi pi-bell', command: () => this.router.navigateByUrl('/notifications') },
    { separator: true },
    { label: 'Sign out', icon: 'pi pi-sign-out', command: () => this.auth.logout() },
  ];

  constructor() {
    this.badge.start();
    inject(DestroyRef).onDestroy(() => this.badge.stop());
    // The shell is created while the first navigation is still running; NavigationEnd (below) sets the header then.
    this.router.events
      .pipe(filter((e) => e instanceof NavigationEnd), takeUntilDestroyed())
      .subscribe(() => {
        this.updateHeader();
        this.badge.refresh();
      });
  }

  protected back(): void {
    if (window.history.length > 1) this.location.back();
    else void this.router.navigateByUrl('/');
  }

  private updateHeader(): void {
    let r = this.router.routerState.snapshot.root;
    while (r.firstChild) r = r.firstChild;
    const data = r.data ?? {};
    this.title.set((data['title'] as string) ?? 'Jhinuk CRM');
    this.showBack.set(!!data['back']);
  }
}
