import { HttpErrorResponse, HttpInterceptorFn, HttpStatusCode } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';

import { problemCode, problemMessage, readBlobProblem } from '../models/problem-details';
import { NotificationService } from '../services/notification.service';
import { SKIP_ERROR_TOAST } from './http-context.tokens';

/**
 * Turns API errors (ProblemDetails) into a toast with the server's message. Callers that show errors inline opt
 * out with SKIP_ERROR_TOAST. 401s are handled by the session flow (refresh or expire), so they never toast here.
 */
export const errorInterceptor: HttpInterceptorFn = (req, next) => {
  const notifications = inject(NotificationService);
  const router = inject(Router);

  return next(req).pipe(
    catchError((error: unknown) => {
      if (!(error instanceof HttpErrorResponse) || error.status === HttpStatusCode.Unauthorized) {
        return throwError(() => error);
      }

      if (error.status === HttpStatusCode.Forbidden && problemCode(error) === 'auth.password_change_required') {
        void router.navigateByUrl('/change-password');
        return throwError(() => error);
      }

      if (!req.context.get(SKIP_ERROR_TOAST)) {
        if (error.error instanceof Blob) {
          void readBlobProblem(error).then((problem) => notifications.error(problemMessage(problem)));
        } else {
          notifications.error(problemMessage(error));
        }
      }
      return throwError(() => error);
    }),
  );
};
