import { HttpContext, HttpContextToken } from '@angular/common/http';

/** No bearer token and no refresh-and-retry (login, refresh-token, logout). */
export const SKIP_AUTH = new HttpContextToken<boolean>(() => false);

/** The caller shows the error itself (inline form errors, verbatim check-in messages), so no toast. */
export const SKIP_ERROR_TOAST = new HttpContextToken<boolean>(() => false);

/** Background request (polling, clock sync): does not drive the global progress bar. */
export const SKIP_LOADING = new HttpContextToken<boolean>(() => false);

/** Context for a request whose errors are shown inline by the caller. */
export function inlineErrors(context = new HttpContext()): HttpContext {
  return context.set(SKIP_ERROR_TOAST, true);
}

/** Context for a quiet background request: no toast, no progress bar. */
export function backgroundRequest(context = new HttpContext()): HttpContext {
  return context.set(SKIP_ERROR_TOAST, true).set(SKIP_LOADING, true);
}

/** Only relative `/api/...` URLs ever receive the access token (never another origin). */
export function isApiUrl(url: string): boolean {
  return url.startsWith('/api/');
}
