import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, Routes, UrlTree } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';

import { ADMIN_USER, EMPLOYEE_USER, flushLogin } from '../../testing/auth-fixtures';
import { AuthService } from '../auth/auth.service';
import { CurrentUser } from '../models/api.models';
import { NotificationService } from '../services/notification.service';
import {
  authGuard,
  employeeProfileGuard,
  guestGuard,
  homeRedirect,
  passwordChangeGuard,
  roleGuard,
  safeReturnUrl,
} from './auth.guards';

@Component({ selector: 'app-test-page', template: 'page', changeDetection: ChangeDetectionStrategy.OnPush })
class TestPageComponent {}

/** The same guard layout as app.routes.ts, with plain components instead of lazy features. */
const TEST_ROUTES: Routes = [
  { path: 'login', canActivate: [guestGuard], component: TestPageComponent },
  { path: 'change-password', canActivate: [authGuard], component: TestPageComponent },
  {
    path: '',
    canActivate: [authGuard, passwordChangeGuard],
    canActivateChild: [passwordChangeGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: homeRedirect },
      {
        path: 'admin',
        canMatch: [roleGuard('Admin')],
        children: [{ path: 'dashboard', component: TestPageComponent }],
      },
      {
        path: 'me',
        canMatch: [employeeProfileGuard],
        children: [{ path: 'dashboard', component: TestPageComponent }],
      },
      { path: 'forbidden', component: TestPageComponent },
    ],
  },
];

describe('Route guards', () => {
  let auth: AuthService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter(TEST_ROUTES),
        {
          provide: NotificationService,
          useValue: jasmine.createSpyObj<NotificationService>('NotificationService', ['success', 'error', 'info']),
        },
      ],
    });
    auth = TestBed.inject(AuthService);
    http = TestBed.inject(HttpTestingController);
  });

  function signInAs(user: CurrentUser): void {
    auth.login({ userNameOrEmail: user.userName, password: 'x' }).subscribe();
    flushLogin(http, user);
  }

  let harness: RouterTestingHarness | null;
  beforeEach(() => (harness = null));

  async function navigate(url: string): Promise<string> {
    harness ??= await RouterTestingHarness.create();
    await harness.navigateByUrl(url);
    return TestBed.inject(Router).url;
  }

  it('SignedOut_ProtectedRoute_RedirectsToLoginWithReturnUrl', async () => {
    expect(await navigate('/me/dashboard')).toBe('/login?returnUrl=%2Fme%2Fdashboard');
  });

  it('SignedOut_Root_GoesToLoginWithoutReturnUrl', async () => {
    expect(await navigate('/')).toBe('/login');
  });

  it('Employee_AdminRoute_RedirectsToForbidden', async () => {
    signInAs(EMPLOYEE_USER);
    expect(await navigate('/admin/dashboard')).toBe('/forbidden');
  });

  it('Admin_AdminRoute_IsAllowed', async () => {
    signInAs(ADMIN_USER);
    expect(await navigate('/admin/dashboard')).toBe('/admin/dashboard');
  });

  it('AdminWithProfile_WorkspaceRoute_IsAllowed', async () => {
    signInAs(ADMIN_USER);
    expect(await navigate('/me/dashboard')).toBe('/me/dashboard');
  });

  it('AdminWithoutProfile_WorkspaceRoute_RedirectsToForbidden', async () => {
    signInAs({ ...ADMIN_USER, employeeId: null });
    expect(await navigate('/me/dashboard')).toBe('/forbidden');
  });

  it('Root_SendsEachRoleToItsHomePage', async () => {
    signInAs(EMPLOYEE_USER);
    expect(await navigate('/')).toBe('/me/dashboard');
    signInAs(ADMIN_USER);
    expect(await navigate('/')).toBe('/admin/dashboard');
  });

  it('MustChangePassword_AnyScreen_RedirectsToChangePassword', async () => {
    signInAs({ ...EMPLOYEE_USER, mustChangePassword: true });
    expect(await navigate('/me/dashboard')).toBe('/change-password');
    expect(await navigate('/forbidden')).toBe('/change-password');
  });

  it('MustChangePassword_ChangePasswordScreen_IsAllowed', async () => {
    signInAs({ ...EMPLOYEE_USER, mustChangePassword: true });
    expect(await navigate('/change-password')).toBe('/change-password');
  });

  it('SignedIn_LoginPage_RedirectsHome', async () => {
    signInAs(ADMIN_USER);
    expect(await navigate('/login')).toBe('/admin/dashboard');
  });

  it('GuardFunctions_ReturnUrlTrees', () => {
    const router = TestBed.inject(Router);
    const result = TestBed.runInInjectionContext(() =>
      authGuard({} as never, { url: '/admin/audit-logs' } as never),
    ) as UrlTree;
    expect(router.serializeUrl(result)).toBe('/login?returnUrl=%2Fadmin%2Faudit-logs');
  });

  describe('safeReturnUrl', () => {
    it('AcceptsInternalPaths', () => {
      expect(safeReturnUrl('/admin/employees?page=2')).toBe('/admin/employees?page=2');
    });

    for (const unsafe of [
      'https://evil.example',
      '//evil.example',
      '/\\evil.example',
      'javascript:alert(1)',
      '/login',
    ]) {
      it(`Rejects_${unsafe}`, () => {
        expect(safeReturnUrl(unsafe)).toBeNull();
      });
    }

    it('RejectsEmpty', () => {
      expect(safeReturnUrl(undefined)).toBeNull();
      expect(safeReturnUrl('')).toBeNull();
    });
  });
});
