import { inject } from '@angular/core';
import { CanActivateFn, CanMatchFn, Router, UrlTree } from '@angular/router';

import { AuthService } from '../auth/auth.service';
import { Role } from '../models/api.models';

// Guards only shape navigation for UX. The API is the authority and enforces every rule again.

/** Signed-in users only; others go to /login?returnUrl=… */
export const authGuard: CanActivateFn = (_route, state) => {
  const auth = inject(AuthService);
  return auth.isAuthenticated() ? true : loginRedirect(inject(Router), state.url);
};

/** While a temporary password is in use, every screen except /change-password redirects there (PLAN §9.2). */
export const passwordChangeGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.mustChangePassword() ? inject(Router).parseUrl('/change-password') : true;
};

/** /login is for signed-out users; a signed-in user goes to their home page. */
export const guestGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.isAuthenticated() ? inject(Router).parseUrl(auth.homeUrl()) : true;
};

/** Role-gated feature areas (canMatch, so the lazy chunk is not even loaded for other roles). */
export function roleGuard(role: Role): CanMatchFn {
  return () => {
    const auth = inject(AuthService);
    const router = inject(Router);
    if (!auth.isAuthenticated()) {
      return loginRedirect(router, currentNavigationUrl(router));
    }
    return auth.hasRole(role) ? true : router.parseUrl('/forbidden');
  };
}

/** "My workspace" needs a linked employee profile (employees, and admins who have one: PLAN D-12). */
export const employeeProfileGuard: CanMatchFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  if (!auth.isAuthenticated()) {
    return loginRedirect(router, currentNavigationUrl(router));
  }
  return auth.hasEmployeeProfile() ? true : router.parseUrl('/forbidden');
};

/** Sends a signed-in user from `/` to their home page. */
export const homeRedirect = (): string => inject(AuthService).homeUrl();

function loginRedirect(router: Router, url: string | null): UrlTree {
  const returnUrl = url && url !== '/' && !url.startsWith('/login') ? url : null;
  return router.createUrlTree(['/login'], returnUrl ? { queryParams: { returnUrl } } : {});
}

function currentNavigationUrl(router: Router): string | null {
  const navigation = router.getCurrentNavigation();
  return navigation ? router.serializeUrl(navigation.extractedUrl) : null;
}

/** Accepts only same-app relative URLs as a post-login target (no open redirects). */
export function safeReturnUrl(value: string | null | undefined): string | null {
  if (!value || !value.startsWith('/') || value.startsWith('//') || value.startsWith('/\\')) {
    return null;
  }
  return value.startsWith('/login') ? null : value;
}
