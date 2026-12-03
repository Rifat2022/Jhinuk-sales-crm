import { Injectable, computed, inject } from '@angular/core';
import { AuthService } from '../core/auth/auth.service';
import { BOTTOM_NAV, MENU, MenuGroup } from '../core/navigation/menu';

/** Menu filtered by the signed-in user's permissions and the enabled modules. */
@Injectable({ providedIn: 'root' })
export class MenuAccess {
  private readonly auth = inject(AuthService);

  readonly groups = computed<MenuGroup[]>(() => {
    this.auth.user();
    return MENU.map((g) => ({
      ...g,
      items: g.items.filter(
        (i) => (!i.permission || this.auth.hasPermission(i.permission)) && (!i.module || this.auth.modules().has(i.module)),
      ),
    })).filter((g) => g.items.length > 0);
  });

  readonly bottomNav = computed(() => {
    this.auth.user();
    const crm = this.auth.modules().has('Crm');
    return BOTTOM_NAV.filter((i) => crm && (!i.permission || this.auth.hasPermission(i.permission)));
  });
}
