import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, Router, RouterStateSnapshot, UrlTree, provideRouter } from '@angular/router';
import { signal } from '@angular/core';
import { AuthService } from './auth.service';
import { authGuard, permissionGuard } from './auth.guards';

describe('auth guards', () => {
  const authenticated = signal(false);
  const perms = new Set<string>();

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: AuthService,
          useValue: { isAuthenticated: authenticated, hasPermission: (p: string | string[]) => (Array.isArray(p) ? p.some((x) => perms.has(x)) : perms.has(p)) },
        },
      ],
    });
  });

  const run = (guard: typeof authGuard, data: Record<string, unknown> = {}, url = '/crm/leads') =>
    TestBed.runInInjectionContext(() => guard({ data } as unknown as ActivatedRouteSnapshot, { url } as RouterStateSnapshot));

  it('sends signed-out users to login with a return URL', () => {
    authenticated.set(false);
    const result = run(authGuard) as UrlTree;
    expect(TestBed.inject(Router).serializeUrl(result)).toBe('/auth/login?returnUrl=%2Fcrm%2Fleads');
  });

  it('lets signed-in users through', () => {
    authenticated.set(true);
    expect(run(authGuard)).toBeTrue();
  });

  it('blocks routes without the required permission', () => {
    perms.clear();
    const blocked = run(permissionGuard, { permission: 'Crm.Leads.View' }) as UrlTree;
    expect(TestBed.inject(Router).serializeUrl(blocked)).toBe('/forbidden');
    perms.add('Crm.Leads.View');
    expect(run(permissionGuard, { permission: 'Crm.Leads.View' })).toBeTrue();
  });
});
