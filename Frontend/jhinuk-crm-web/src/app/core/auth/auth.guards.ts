import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

/** Requires a signed-in user; otherwise go to the login page and come back afterwards. */
export const authGuard: CanActivateFn = (_route, state) => {
  const auth = inject(AuthService);
  return auth.isAuthenticated() ? true : inject(Router).createUrlTree(['/auth/login'], { queryParams: { returnUrl: state.url } });
};

/** Only for signed-out visitors (login, register...). */
export const guestGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.isAuthenticated() ? inject(Router).createUrlTree([auth.homeUrl()]) : true;
};

/** Requires any permission listed in route data `permission` (string or string[]). */
export const permissionGuard: CanActivateFn = (route) => {
  const auth = inject(AuthService);
  const required = route.data['permission'] as string | string[] | undefined;
  if (!required || auth.hasPermission(required)) return true;
  return inject(Router).createUrlTree(['/forbidden']);
};

/** Requires the business module in route data `module` to be enabled. */
export const moduleGuard: CanActivateFn = (route) => {
  const auth = inject(AuthService);
  const module = route.data['module'] as string | undefined;
  return !module || auth.modules().has(module) ? true : inject(Router).createUrlTree(['/forbidden']);
};

/** Sends "/" to the right home page for this user. */
export const homeRedirectGuard: CanActivateFn = () => inject(Router).createUrlTree([inject(AuthService).homeUrl()]);
