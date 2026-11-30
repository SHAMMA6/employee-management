import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { ADMIN_USER, authResponse, EMPLOYEE_USER, flushLogin } from '../../testing/auth-fixtures';
import { AuthService } from '../auth/auth.service';
import { CurrentUser, DemoClockResponse } from '../models/api.models';
import { DemoClockService } from './demo-clock.service';
import { NotificationService } from './notification.service';

const SIMULATED: DemoClockResponse = {
  simulatedLocalTime: '2026-11-30T08:00:00',
  isActive: true,
  timeZoneId: 'Asia/Dubai',
};

describe('DemoClockService', () => {
  let service: DemoClockService;
  let auth: AuthService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        {
          provide: NotificationService,
          useValue: jasmine.createSpyObj<NotificationService>('NotificationService', ['success', 'error', 'info']),
        },
      ],
    });
    service = TestBed.inject(DemoClockService);
    auth = TestBed.inject(AuthService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  function signInAs(user: CurrentUser): void {
    auth.login({ userNameOrEmail: user.userName, password: 'x' }).subscribe();
    flushLogin(http, user, 'before-clock-change');
  }

  it('Sync_AdminWithDemoClockEnabled_ShowsToolsAndState', () => {
    signInAs(ADMIN_USER);
    service.sync().subscribe();
    http.expectOne('/api/dev/clock').flush(SIMULATED);

    expect(service.toolsAvailable()).toBeTrue();
    expect(service.isActive()).toBeTrue();
    expect(service.state()?.localTime).toBe('2026-11-30T08:00:00');
  });

  it('Sync_DemoClockDisabled_HidesToolsQuietly', () => {
    signInAs(ADMIN_USER);
    service.sync().subscribe();
    http.expectOne('/api/dev/clock').flush(null, { status: 404, statusText: 'Not Found' });

    expect(service.toolsAvailable()).toBeFalse();
    expect(service.isActive()).toBeFalse();
    expect(TestBed.inject(NotificationService).error).not.toHaveBeenCalled();
  });

  it('Sync_Employee_ReadsTheFlagFromTodayAttendance', () => {
    signInAs(EMPLOYEE_USER);
    service.sync().subscribe();
    http.expectOne('/api/me/attendance/today').flush({
      businessDate: '2026-11-30',
      serverTimeUtc: '2026-11-30T04:00:00Z',
      serverTimeLocal: '2026-11-30T08:00:00',
      timeZoneId: 'Asia/Dubai',
      checkInWindowStart: '07:30',
      checkInWindowEnd: '09:00',
      lateAfter: '08:30',
      windowState: 'Open',
      record: null,
      isDemoClock: true,
    });

    expect(service.toolsAvailable()).toBeFalse();
    expect(service.isActive()).toBeTrue();
  });

  it('Set_RenewsTheSessionRightAfterMovingTheClock', () => {
    signInAs(ADMIN_USER);
    let done = false;
    service.set({ time: '08:00' }).subscribe(() => (done = true));

    const put = http.expectOne('/api/dev/clock');
    expect(put.request.method).toBe('PUT');
    expect(put.request.body).toEqual({ time: '08:00' });
    put.flush(SIMULATED);

    expect(done).toBeFalse();
    http.expectOne('/api/auth/refresh-token').flush(authResponse(ADMIN_USER, 'after-clock-change'));

    expect(done).toBeTrue();
    expect(auth.accessToken()).toBe('after-clock-change');
    expect(service.changes()).toBe(1);
  });

  it('Reset_ReturnsToRealTime', () => {
    signInAs(ADMIN_USER);
    service.reset().subscribe();
    const del = http.expectOne('/api/dev/clock');
    expect(del.request.method).toBe('DELETE');
    del.flush({ ...SIMULATED, isActive: false });
    http.expectOne('/api/auth/refresh-token').flush(authResponse(ADMIN_USER));

    expect(service.isActive()).toBeFalse();
  });
});
