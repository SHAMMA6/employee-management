import { HttpClient, HttpContext, HttpErrorResponse, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';

import { ADMIN_USER, authResponse, flushLogin, problem } from '../../testing/auth-fixtures';
import { AuthService, SESSION_EXPIRED_MESSAGE } from '../auth/auth.service';
import { NotificationService } from '../services/notification.service';
import { LoadingService } from '../services/loading.service';
import { authInterceptor } from './auth.interceptor';
import { errorInterceptor } from './error.interceptor';
import { SKIP_AUTH, SKIP_ERROR_TOAST, SKIP_LOADING } from './http-context.tokens';
import { loadingInterceptor } from './loading.interceptor';
import { refreshInterceptor } from './refresh.interceptor';

const UNAUTHORIZED = { status: 401, statusText: 'Unauthorized' };
const EXPIRED = problem(401, 'auth.unauthenticated', 'Authentication is required to access this resource.');

describe('HTTP interceptors', () => {
  let http: HttpTestingController;
  let client: HttpClient;
  let auth: AuthService;
  let router: Router;
  let notifications: jasmine.SpyObj<NotificationService>;

  beforeEach(() => {
    notifications = jasmine.createSpyObj<NotificationService>('NotificationService', ['success', 'error', 'info']);
    TestBed.configureTestingModule({
      providers: [
        // Same order as app.config.ts.
        provideHttpClient(
          withInterceptors([loadingInterceptor, errorInterceptor, refreshInterceptor, authInterceptor]),
        ),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: NotificationService, useValue: notifications },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    client = TestBed.inject(HttpClient);
    auth = TestBed.inject(AuthService);
    router = TestBed.inject(Router);
    spyOn(router, 'navigate').and.resolveTo(true);
    spyOn(router, 'navigateByUrl').and.resolveTo(true);
  });

  afterEach(() => http.verify());

  function signIn(token = 'token-1'): void {
    auth.login({ userNameOrEmail: 'admin', password: 'x' }).subscribe();
    flushLogin(http, ADMIN_USER, token);
  }

  describe('auth', () => {
    it('ApiRequest_WithSession_AttachesBearerToken', () => {
      signIn('abc');
      client.get('/api/employees').subscribe();
      expect(http.expectOne('/api/employees').request.headers.get('Authorization')).toBe('Bearer abc');
    });

    it('ApiRequest_WithoutSession_SendsNoAuthorizationHeader', () => {
      client.get('/api/employees').subscribe();
      expect(http.expectOne('/api/employees').request.headers.has('Authorization')).toBeFalse();
    });

    it('SkipAuthOrOtherOrigin_NeverReceivesTheToken', () => {
      signIn('abc');
      client.post('/api/auth/logout', null, { context: new HttpContext().set(SKIP_AUTH, true) }).subscribe();
      client.get('https://elsewhere.example/api/employees').subscribe();
      client.get('/assets/config.json').subscribe();

      expect(http.expectOne('/api/auth/logout').request.headers.has('Authorization')).toBeFalse();
      expect(
        http.expectOne('https://elsewhere.example/api/employees').request.headers.has('Authorization'),
      ).toBeFalse();
      expect(http.expectOne('/assets/config.json').request.headers.has('Authorization')).toBeFalse();
    });
  });

  describe('refresh', () => {
    it('Unauthorized_RefreshesOnceAndRetriesWithTheNewToken', () => {
      signIn('old');
      let body: unknown;
      client.get('/api/dashboard/summary').subscribe((value) => (body = value));

      http.expectOne('/api/dashboard/summary').flush(EXPIRED, UNAUTHORIZED);
      http.expectOne('/api/auth/refresh-token').flush(authResponse(ADMIN_USER, 'new'));
      const retry = http.expectOne('/api/dashboard/summary');
      expect(retry.request.headers.get('Authorization')).toBe('Bearer new');
      retry.flush({ ok: true });

      expect(body).toEqual({ ok: true });
      expect(notifications.error).not.toHaveBeenCalled();
    });

    it('ConcurrentUnauthorized_ShareASingleRefresh', () => {
      signIn('old');
      const results: unknown[] = [];
      client.get('/api/a').subscribe((v) => results.push(v));
      client.get('/api/b').subscribe((v) => results.push(v));
      client.get('/api/c').subscribe((v) => results.push(v));

      http.expectOne('/api/a').flush(EXPIRED, UNAUTHORIZED);
      http.expectOne('/api/b').flush(EXPIRED, UNAUTHORIZED);
      http.expectOne('/api/c').flush(EXPIRED, UNAUTHORIZED);

      const refreshes = http.match('/api/auth/refresh-token');
      expect(refreshes.length).toBe(1);
      refreshes[0].flush(authResponse(ADMIN_USER, 'new'));

      for (const url of ['/api/a', '/api/b', '/api/c']) {
        const retry = http.expectOne(url);
        expect(retry.request.headers.get('Authorization')).toBe('Bearer new');
        retry.flush(url);
      }
      expect(results.length).toBe(3);
    });

    it('RefreshFails_ExpiresSessionAndRedirectsToLoginWithReturnUrl', () => {
      signIn('old');
      spyOnProperty(router, 'url', 'get').and.returnValue('/admin/employees');
      let error: HttpErrorResponse | undefined;
      client.get('/api/employees').subscribe({ error: (e: HttpErrorResponse) => (error = e) });

      http.expectOne('/api/employees').flush(EXPIRED, UNAUTHORIZED);
      http
        .expectOne('/api/auth/refresh-token')
        .flush(problem(401, 'auth.refresh_invalid', SESSION_EXPIRED_MESSAGE), UNAUTHORIZED);

      expect(error?.status).toBe(401);
      expect(auth.isAuthenticated()).toBeFalse();
      expect(router.navigate).toHaveBeenCalledWith(['/login'], { queryParams: { returnUrl: '/admin/employees' } });
      expect(notifications.error).toHaveBeenCalledOnceWith(SESSION_EXPIRED_MESSAGE);
    });

    it('RetriedRequestUnauthorizedAgain_DoesNotRefreshTwice', () => {
      signIn('old');
      let failed = false;
      client.get('/api/employees').subscribe({ error: () => (failed = true) });

      http.expectOne('/api/employees').flush(EXPIRED, UNAUTHORIZED);
      http.expectOne('/api/auth/refresh-token').flush(authResponse(ADMIN_USER, 'new'));
      http.expectOne('/api/employees').flush(EXPIRED, UNAUTHORIZED);

      http.expectNone('/api/auth/refresh-token');
      expect(failed).toBeTrue();
    });

    it('DeactivatedAccount_ExpiresSessionWithTheExactSpecMessage', () => {
      signIn('old');
      const message = 'Your account is inactive. Please contact the administrator.';
      client.get('/api/me/profile').subscribe({ error: () => undefined });

      http.expectOne('/api/me/profile').flush(problem(401, 'account.inactive', message), UNAUTHORIZED);

      http.expectNone('/api/auth/refresh-token');
      expect(auth.isAuthenticated()).toBeFalse();
      expect(notifications.error).toHaveBeenCalledOnceWith(message);
    });

    it('UnauthorizedWithoutSession_IsNotRefreshed', () => {
      let status = 0;
      client.get('/api/employees').subscribe({ error: (error: HttpErrorResponse) => (status = error.status) });
      http.expectOne('/api/employees').flush(EXPIRED, UNAUTHORIZED);
      http.expectNone('/api/auth/refresh-token');
      expect(status).toBe(401); // passed straight to the caller
    });
  });

  describe('error', () => {
    it('ServerError_ShowsTheServerMessageAsToast', () => {
      client.get('/api/employees/1').subscribe({ error: () => undefined });
      http
        .expectOne('/api/employees/1')
        .flush(problem(404, 'employee.not_found', 'Employee not found.'), { status: 404, statusText: 'Not Found' });
      expect(notifications.error).toHaveBeenCalledOnceWith('Employee not found.');
    });

    it('SkipErrorToast_LeavesTheErrorToTheCaller', () => {
      let caught: HttpErrorResponse | undefined;
      client
        .post('/api/attendance/check-in', null, { context: new HttpContext().set(SKIP_ERROR_TOAST, true) })
        .subscribe({ error: (e: HttpErrorResponse) => (caught = e) });
      http
        .expectOne('/api/attendance/check-in')
        .flush(problem(409, 'attendance.already_checked_in', 'You have already checked in today.'), {
          status: 409,
          statusText: 'Conflict',
        });

      expect(notifications.error).not.toHaveBeenCalled();
      expect(caught?.error.detail).toBe('You have already checked in today.');
    });

    it('NetworkFailure_ShowsAConnectionMessage', () => {
      client.get('/api/employees').subscribe({ error: () => undefined });
      http.expectOne('/api/employees').error(new ProgressEvent('error'), { status: 0, statusText: 'Unknown Error' });
      expect(notifications.error).toHaveBeenCalledOnceWith(
        'Cannot reach the server. Check your connection and try again.',
      );
    });

    it('PasswordChangeRequired_RedirectsToChangePasswordWithoutToast', () => {
      client.get('/api/employees').subscribe({ error: () => undefined });
      http
        .expectOne('/api/employees')
        .flush(problem(403, 'auth.password_change_required', 'You must change your password before continuing.'), {
          status: 403,
          statusText: 'Forbidden',
        });

      expect(router.navigateByUrl).toHaveBeenCalledWith('/change-password');
      expect(notifications.error).not.toHaveBeenCalled();
    });
  });

  describe('loading', () => {
    it('ForegroundRequests_DriveTheProgressBar_BackgroundRequestsDoNot', () => {
      const loading = TestBed.inject(LoadingService);
      client.get('/api/a').subscribe();
      client.get('/api/clock', { context: new HttpContext().set(SKIP_LOADING, true) }).subscribe();
      expect(loading.isLoading()).toBeTrue();

      http.expectOne('/api/a').flush({});
      expect(loading.isLoading()).toBeFalse();
      http.expectOne('/api/clock').flush({});
      expect(loading.isLoading()).toBeFalse();
    });
  });
});
