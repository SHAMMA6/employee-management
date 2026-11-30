import { HttpHeaders, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { provideRouter, Router } from '@angular/router';

import { NotificationService } from '../../../core/services/notification.service';
import { ADMIN_USER, authResponse, EMPLOYEE_USER, problem } from '../../../testing/auth-fixtures';
import { LoginComponent } from './login.component';

const INACTIVE = 'Your account is inactive. Please contact the administrator.';

describe('LoginComponent', () => {
  let fixture: ComponentFixture<LoginComponent>;
  let http: HttpTestingController;
  let router: Router;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [LoginComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideNoopAnimations(),
        {
          provide: NotificationService,
          useValue: jasmine.createSpyObj<NotificationService>('NotificationService', ['success', 'error', 'info']),
        },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    spyOn(router, 'navigateByUrl').and.resolveTo(true);
    fixture = TestBed.createComponent(LoginComponent);
    fixture.detectChanges();
  });

  afterEach(() => http.verify());

  function element(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function submit(user = 'admin', password = 'Secret#123'): void {
    const inputs = element().querySelectorAll('input');
    inputs[0].value = user;
    inputs[0].dispatchEvent(new Event('input'));
    inputs[1].value = password;
    inputs[1].dispatchEvent(new Event('input'));
    element().querySelector('form')!.dispatchEvent(new Event('submit'));
    fixture.detectChanges();
  }

  function alertText(): string {
    return element().querySelector('[role="alert"] span')?.textContent?.trim() ?? '';
  }

  it('EmptyForm_ShowsInlineValidationAndSendsNothing', () => {
    element().querySelector('form')!.dispatchEvent(new Event('submit'));
    fixture.detectChanges();

    expect(element().textContent).toContain('Enter your username or email.');
    expect(element().textContent).toContain('Enter your password.');
    http.expectNone('/api/auth/login');
  });

  it('InactiveAccount_ShowsTheExactSpecMessage', () => {
    submit();
    http.expectOne('/api/auth/login').flush(problem(403, 'account.inactive', INACTIVE), {
      status: 403,
      statusText: 'Forbidden',
    });
    fixture.detectChanges();

    expect(alertText()).toBe(INACTIVE);
  });

  it('RateLimited_ShowsTheWaitTime', () => {
    submit();
    http
      .expectOne('/api/auth/login')
      .flush(problem(429, 'rate_limited', 'Too many requests. Please wait and try again.'), {
        status: 429,
        statusText: 'Too Many Requests',
        headers: new HttpHeaders({ 'Retry-After': '42' }),
      });
    fixture.detectChanges();

    expect(alertText()).toBe('Too many requests. Please wait and try again. You can try again in 42 seconds.');
  });

  it('InvalidCredentials_ClearsThePasswordAndShowsTheMessage', () => {
    submit('admin', 'wrong');
    http.expectOne('/api/auth/login').flush(problem(401, 'auth.invalid_credentials', 'Invalid username or password.'), {
      status: 401,
      statusText: 'Unauthorized',
    });
    fixture.detectChanges();

    expect(alertText()).toBe('Invalid username or password.');
    expect(element().querySelectorAll('input')[1].value).toBe('');
  });

  it('Success_NavigatesToTheSafeReturnUrl', () => {
    fixture.componentRef.setInput('returnUrl', '/admin/employees');
    submit();
    http.expectOne('/api/auth/login').flush(authResponse(ADMIN_USER));
    expect(router.navigateByUrl).toHaveBeenCalledWith('/admin/employees');
  });

  it('Success_IgnoresAnExternalReturnUrl', () => {
    fixture.componentRef.setInput('returnUrl', '//evil.example/phish');
    submit();
    http.expectOne('/api/auth/login').flush(authResponse(EMPLOYEE_USER));
    expect(router.navigateByUrl).toHaveBeenCalledWith('/me/dashboard');
  });

  it('TemporaryPassword_GoesToChangePassword', () => {
    submit('EMP-00002', 'Temp#123456');
    http.expectOne('/api/auth/login').flush(authResponse({ ...EMPLOYEE_USER, mustChangePassword: true }));
    expect(router.navigateByUrl).toHaveBeenCalledWith('/change-password');
  });
});
