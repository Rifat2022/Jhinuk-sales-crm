import { Injectable, signal } from '@angular/core';

/** Phone-sized screens get the app-style layout (top app bar + bottom navigation); larger ones the sidebar layout. */
@Injectable({ providedIn: 'root' })
export class LayoutService {
  private readonly query = window.matchMedia('(max-width: 1023px)');
  readonly isMobile = signal(this.query.matches);
  readonly sidebarCollapsed = signal(localStorage.getItem('jhinuk_sidebar') === 'collapsed');
  /** Title shown in the mobile app bar; pages set it on init. */
  readonly title = signal('Jhinuk CRM');

  constructor() {
    this.query.addEventListener('change', (e) => this.isMobile.set(e.matches));
  }

  toggleSidebar(): void {
    this.sidebarCollapsed.update((v) => !v);
    localStorage.setItem('jhinuk_sidebar', this.sidebarCollapsed() ? 'collapsed' : 'open');
  }
}
