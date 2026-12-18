import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';
import { Role } from './models';

/**
 * Allows only the given roles, or any signed-in user if none are given. This is for a clear experience only:
 * the API checks every request itself.
 */
export const requireRole = (...roles: Role[]): CanActivateFn => (_route, state) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const role = auth.role();
  if (!role) return router.createUrlTree(['/login'], { queryParams: { returnUrl: state.url } });
  return roles.length === 0 || roles.includes(role) || router.parseUrl(auth.home);
};

/** Keeps signed-in users away from the sign-in and registration pages. */
export const guestOnly: CanActivateFn = () => {
  const auth = inject(AuthService);
  return !auth.role() || inject(Router).parseUrl(auth.home);
};
