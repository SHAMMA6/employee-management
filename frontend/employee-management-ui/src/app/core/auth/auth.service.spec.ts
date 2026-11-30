import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';

import { ADMIN_USER, authResponse, EMPLOYEE_USER, flushLogin, problem } from '../../testing/auth-fixtures';
import { SKIP_AUTH } from '../http/http-context.tokens';
import { NotificationService } from '../services/notification.service';
import { AuthService, SESSION_EXPIRED_MESSAGE } from './auth.service';

describe('AuthService', () => {
  let service: AuthService;
  let http: HttpTestingController;
  let router: Router;
  let notifications: jasmine.SpyObj<NotificationService>;

  beforeEach(() => {
    notifications = jasmine.createSpyObj<NotificationService>('NotificationService', ['success', 'error', 'info']);
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: NotificationService, useValue: notifications },
      ],
    });
    service = TestBed.inject(AuthService);
    http = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    spyOn(router, 'navigateByUrl').and.resolveTo(true);
    spyOn(router, 'navigate').and.resolveTo(true);
  });

  afterEach(() => http.verify());

  it('Login_ValidCredentials_StoresSessionInMemoryAndExposesUser', () => {
    let signedIn: unknown;
    service.login({ userNameOrEmail: 'admin', password: 'Secret#123' }).subscribe((user) => (signedIn = user));

    const req = http.expectOne('/api/auth/login');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ userNameOrEmail: 'admin', password: 'Secret#123' });
    expect(req.request.context.get(SKIP_AUTH)).toBeTrue();
    req.flush(authResponse(ADMIN_USER, 'access-abc'));

    expect(signedIn).toEqual(ADMIN_USER);
    expect(service.isAuthenticated()).toBeTrue();
    expect(service.accessToken()).toBe('access-abc');
    expect(service.isAdmin()).toBeTrue();
    expect(service.hasEmployeeProfile()).toBeTrue();
  });

  it('Login_InvalidCredentials_StaysSignedOutAndPropagatesError', () => {
    let failed = false;
    service.login({ userNameOrEmail: 'admin', password: 'wrong' }).subscribe({ error: () => (failed = true) });
    http.expectOne('/api/auth/login').flush(problem(401, 'auth.invalid_credentials', 'Invalid username or password.'), {
      status: 401,
      statusText: 'Unauthorized',
    });

    expect(failed).toBeTrue();
    expect(service.isAuthenticated()).toBeFalse();
    expect(service.accessToken()).toBeNull();
  });

  it('Refresh_ConcurrentCallers_SendOneRequestAndShareTheResult', () => {
    const results: string[] = [];
    service.refresh().subscribe((r) => results.push(r.accessToken));
    service.refresh().subscribe((r) => results.push(r.accessToken));
    service.refresh().subscribe((r) => results.push(r.accessToken));

    const requests = http.match('/api/auth/refresh-token');
    expect(requests.length).toBe(1);
    requests[0].flush(authResponse(EMPLOYEE_USER, 'rotated'));

    expect(results).toEqual(['rotated', 'rotated', 'rotated']);
    expect(service.accessToken()).toBe('rotated');
  });

  it('Refresh_AfterPreviousCompleted_SendsANewRequest', () => {
    service.refresh().subscribe();
    http.expectOne('/api/auth/refresh-token').flush(authResponse(EMPLOYEE_USER, 'first'));
    service.refresh().subscribe();
    http.expectOne('/api/auth/refresh-token').flush(authResponse(EMPLOYEE_USER, 'second'));

    expect(service.accessToken()).toBe('second');
  });

  it('RestoreSession_WithValidCookie_RestoresTheUser', async () => {
    const restored = service.restoreSession();
    http.expectOne('/api/auth/refresh-token').flush(authResponse(EMPLOYEE_USER));
    await restored;

    expect(service.user()).toEqual(EMPLOYEE_USER);
  });

  it('RestoreSession_WithoutCookie_ResolvesSignedOut', async () => {
    const restored = service.restoreSession();
    http
      .expectOne('/api/auth/refresh-token')
      .flush(problem(401, 'auth.refresh_invalid', 'Your session has expired. Please sign in again.'), {
        status: 401,
        statusText: 'Unauthorized',
      });
    await restored;

    expect(service.isAuthenticated()).toBeFalse();
    expect(notifications.error).not.toHaveBeenCalled();
  });

  it('Logout_ServerCallFails_StillClearsStateAndGoesToLogin', async () => {
    service.login({ userNameOrEmail: 'admin', password: 'x' }).subscribe();
    flushLogin(http, ADMIN_USER);

    const done = service.logout();
    const req = http.expectOne('/api/auth/logout');
    expect(req.request.context.get(SKIP_AUTH)).toBeTrue();
    req.flush(null, { status: 500, statusText: 'Server Error' });
    await done;

    expect(service.isAuthenticated()).toBeFalse();
    expect(service.accessToken()).toBeNull();
    expect(router.navigateByUrl).toHaveBeenCalledWith('/login');
  });

  it('ExpireSession_CalledTwice_ClearsOnceWithOneToastAndKeepsReturnUrl', () => {
    service.login({ userNameOrEmail: 'admin', password: 'x' }).subscribe();
    flushLogin(http, ADMIN_USER);
    spyOnProperty(router, 'url', 'get').and.returnValue('/admin/employees?page=2');

    service.expireSession();
    service.expireSession();

    expect(service.isAuthenticated()).toBeFalse();
    expect(notifications.error).toHaveBeenCalledOnceWith(SESSION_EXPIRED_MESSAGE);
    expect(router.navigate).toHaveBeenCalledOnceWith(['/login'], {
      queryParams: { returnUrl: '/admin/employees?page=2' },
    });
  });

  it('HomeUrl_DependsOnRoleAndProfile', () => {
    expect(service.homeUrl()).toBe('/login');

    service.login({ userNameOrEmail: 'admin', password: 'x' }).subscribe();
    flushLogin(http, ADMIN_USER);
    expect(service.homeUrl()).toBe('/admin/dashboard');

    service.login({ userNameOrEmail: 'EMP-00002', password: 'x' }).subscribe();
    flushLogin(http, EMPLOYEE_USER);
    expect(service.homeUrl()).toBe('/me/dashboard');

    service.login({ userNameOrEmail: 'x', password: 'x' }).subscribe();
    flushLogin(http, { ...EMPLOYEE_USER, employeeId: null });
    expect(service.homeUrl()).toBe('/forbidden');
  });

  it('ChangePassword_Success_StartsTheNewSession', () => {
    service.login({ userNameOrEmail: 'EMP-00002', password: 'Temp#1234567' }).subscribe();
    flushLogin(http, { ...EMPLOYEE_USER, mustChangePassword: true }, 'temp-token');
    expect(service.mustChangePassword()).toBeTrue();

    service.changePassword({ currentPassword: 'Temp#1234567', newPassword: 'New#Pass1234' }).subscribe();
    http.expectOne('/api/auth/change-password').flush(authResponse(EMPLOYEE_USER, 'new-token'));

    expect(service.mustChangePassword()).toBeFalse();
    expect(service.accessToken()).toBe('new-token');
  });

  it('AuthFlows_NeverTouchWebStorage', async () => {
    // PLAN S14: no tokens (or anything auth-related) in localStorage/sessionStorage.
    const storageCalls = [
      spyOn(Storage.prototype, 'setItem').and.callThrough(),
      spyOn(Storage.prototype, 'getItem').and.callThrough(),
      spyOn(Storage.prototype, 'removeItem').and.callThrough(),
      spyOn(Storage.prototype, 'clear').and.callThrough(),
    ];

    service.login({ userNameOrEmail: 'admin', password: 'x' }).subscribe();
    flushLogin(http, ADMIN_USER);
    service.refresh().subscribe();
    http.expectOne('/api/auth/refresh-token').flush(authResponse(ADMIN_USER, 'rotated'));
    service.accessToken();
    const loggedOut = service.logout();
    http.expectOne('/api/auth/logout').flush(null, { status: 204, statusText: 'No Content' });
    await loggedOut;

    for (const spy of storageCalls) {
      expect(spy).not.toHaveBeenCalled();
    }
  });
});
