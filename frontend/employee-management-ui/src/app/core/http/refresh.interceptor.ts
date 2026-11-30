import { HttpErrorResponse, HttpInterceptorFn, HttpStatusCode } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, switchMap, throwError } from 'rxjs';

import { AuthService } from '../auth/auth.service';
import { problemCode, problemMessage } from '../models/problem-details';
import { isApiUrl, SKIP_AUTH } from './http-context.tokens';

/**
 * On 401 from an API call, renews the session once (single-flight, see AuthService.refresh) and retries the
 * request once. If the refresh fails the session is expired and the user is sent to /login with a returnUrl.
 * Runs before authInterceptor, so the retried request picks up the new token.
 */
export const refreshInterceptor: HttpInterceptorFn = (req, next) => {
  if (req.context.get(SKIP_AUTH) || !isApiUrl(req.url)) {
    return next(req);
  }

  const auth = inject(AuthService);
  const tokenAtSend = auth.accessToken();

  return next(req).pipe(
    catchError((error: unknown) => {
      if (!(error instanceof HttpErrorResponse) || error.status !== HttpStatusCode.Unauthorized || !tokenAtSend) {
        return throwError(() => error);
      }

      // A deactivated or deleted account: refreshing can't help (PLAN D-32). Show the server's exact message.
      if (problemCode(error) === 'account.inactive') {
        auth.expireSession(problemMessage(error));
        return throwError(() => error);
      }

      // Another request already renewed the session while this one was in flight: just retry with the new token.
      const current = auth.accessToken();
      if (current && current !== tokenAtSend) {
        return next(req);
      }
      if (!current) {
        return throwError(() => error);
      }

      return auth.refresh().pipe(
        catchError(() => {
          auth.expireSession();
          return throwError(() => error);
        }),
        switchMap(() => next(req)),
      );
    }),
  );
};
