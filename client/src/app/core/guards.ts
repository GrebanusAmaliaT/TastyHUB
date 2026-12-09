import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthStore } from './auth.store';

/** Cere autentificare; după login utilizatorul revine la pagina de unde a plecat. */
export const authGuard: CanActivateFn = (_r, state) => {
  const auth = inject(AuthStore);
  if (auth.isLoggedIn()) return true;
  return inject(Router).createUrlTree(['/autentificare'], { queryParams: { returnUrl: state.url } });
};

export const roleGuard = (...roles: string[]): CanActivateFn => (_r, state) => {
  const auth = inject(AuthStore);
  const router = inject(Router);
  if (!auth.isLoggedIn()) return router.createUrlTree(['/autentificare'], { queryParams: { returnUrl: state.url } });
  return roles.some((r) => auth.roles().includes(r)) ? true : router.createUrlTree(['/']);
};
