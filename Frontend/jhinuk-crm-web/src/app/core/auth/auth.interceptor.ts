import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, switchMap, throwError } from 'rxjs';
import { DeviceService } from '../platform/device.service';
import { AuthService } from './auth.service';

const isApi = (req: HttpRequest<unknown>) => req.url.startsWith('/api/') || req.url.startsWith('/uploads/');
const isAuthEndpoint = (req: HttpRequest<unknown>) => /\/api\/v1\/auth\/(login|register|refresh|logout|external|otp)/.test(req.url);

/** Points API calls at the right origin, adds the bearer token and device headers, refreshes once on 401. */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  if (!isApi(req)) return next(req);
  const auth = inject(AuthService);
  const device = inject(DeviceService);

  const build = (token: string | null) =>
    req.clone({
      url: device.apiOrigin + req.url,
      setHeaders: { ...device.headers(), ...(token ? { Authorization: `Bearer ${token}` } : {}) },
    });

  return next(build(auth.accessToken())).pipe(
    catchError((error: unknown) => {
      const retry = error instanceof HttpErrorResponse && error.status === 401 && !isAuthEndpoint(req) && auth.accessToken() !== null;
      if (!retry) return throwError(() => error);
      return auth.refresh().pipe(switchMap((token) => (token ? next(build(token)) : throwError(() => error))));
    }),
  );
};
