import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { AuthStore } from './auth.store';

/** Atașează token-ul JWT la cererile către /api; la 401 închide sesiunea și cere autentificare. */
export const jwtInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthStore);
  const router = inject(Router);
  const token = auth.token();
  const isApi = req.url.startsWith('/api') || req.url.includes('/api/');
  const authReq = token && isApi ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : req;
  return next(authReq).pipe(
    catchError((err: unknown) => {
      if (err instanceof HttpErrorResponse && err.status === 401 && token && !req.url.includes('/api/auth/login')) {
        auth.logout(false);
        router.navigate(['/autentificare'], { queryParams: { returnUrl: router.url, expirat: 1 } });
      }
      return throwError(() => err);
    })
  );
};
