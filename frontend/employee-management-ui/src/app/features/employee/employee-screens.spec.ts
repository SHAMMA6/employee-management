import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, fakeAsync, TestBed, tick } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { provideRouter } from '@angular/router';

import { MyProfile } from '../../core/models/api.models';
import { BreakpointService } from '../../core/services/breakpoint.service';
import { NotificationService } from '../../core/services/notification.service';
import { fakeBreakpoints } from '../../testing/admin-fixtures';
import { problem } from '../../testing/auth-fixtures';
import { myRecord, todayAttendance, weeklySummary } from '../../testing/employee-fixtures';
import { MyAttendanceComponent } from './attendance-history/my-attendance.component';
import { EmployeeDashboardComponent } from './dashboard/employee-dashboard.component';
import { ProfileComponent } from './profile/profile.component';
import { SignatureCaptureComponent } from './profile/signature-capture.component';

const DUPLICATE = 'You have already checked in today.';
const OUTSIDE_WINDOW = 'Check-in is allowed only between 7:30 AM and 9:00 AM.';
const INACTIVE = 'Your account is inactive. Please contact the administrator.';

describe('employee screens', () => {
  let http: HttpTestingController;
  let notifications: jasmine.SpyObj<NotificationService>;
  let breakpoints: ReturnType<typeof fakeBreakpoints>;

  beforeEach(() => {
    notifications = jasmine.createSpyObj<NotificationService>('NotificationService', ['success', 'error', 'info']);
    breakpoints = fakeBreakpoints(false);
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideNoopAnimations(),
        { provide: BreakpointService, useValue: breakpoints.service },
        { provide: NotificationService, useValue: notifications },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  function text(fixture: ComponentFixture<unknown>): string {
    return ((fixture.nativeElement as HTMLElement).textContent ?? '').replace(/\s+/g, ' ');
  }

  function buttonNamed(fixture: ComponentFixture<unknown>, label: string): HTMLButtonElement | undefined {
    return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll<HTMLButtonElement>('button')).find(
      (button) => button.textContent?.trim().endsWith(label),
    );
  }

  describe('EmployeeDashboardComponent', () => {
    function create(today = todayAttendance()): ComponentFixture<EmployeeDashboardComponent> {
      const fixture = TestBed.createComponent(EmployeeDashboardComponent);
      fixture.detectChanges();
      http.expectOne('/api/me/attendance/today').flush(today);
      http.expectOne((req) => req.url === '/api/me/attendance/weekly-summary').flush(weeklySummary());
      fixture.detectChanges();
      return fixture;
    }

    function result(fixture: ComponentFixture<unknown>): string {
      return (
        (fixture.nativeElement as HTMLElement)
          .querySelector('[data-testid="action-result"] span')
          ?.textContent?.trim() ?? ''
      );
    }

    it('ShowsTheServerClockWindowAndDemoBadge', () => {
      const fixture = create();
      expect(text(fixture)).toContain('08:00:0');
      expect(text(fixture)).toContain('Asia/Dubai');
      expect(text(fixture)).toContain('Open until 9:00 AM');
      expect(text(fixture)).toContain('Demo clock');
    });

    it('CheckIn_ShowsTheServerSuccessMessageVerbatimAndReloads', () => {
      const fixture = create();
      buttonNamed(fixture, 'Check in')!.click();
      const request = http.expectOne('/api/attendance/check-in');
      expect(request.request.method).toBe('POST');
      expect(request.request.body).toBeNull(); // the client never sends a time (S12)
      request.flush(
        { message: 'Checked in successfully at 8:00 AM.', record: myRecord() },
        { status: 201, statusText: 'Created' },
      );
      fixture.detectChanges();

      expect(result(fixture)).toBe('Checked in successfully at 8:00 AM.');
      // Announced once, by the card's live region; no snackbar repeating it.
      const region = (fixture.nativeElement as HTMLElement).querySelector('[data-testid="action-result"]');
      expect(region?.getAttribute('aria-live')).toBe('polite');
      expect(notifications.success).not.toHaveBeenCalled();
      http.expectOne('/api/me/attendance/today').flush(todayAttendance({ record: myRecord() }));
      http.expectOne((req) => req.url === '/api/me/attendance/weekly-summary').flush(weeklySummary());
      fixture.detectChanges();
      expect(buttonNamed(fixture, 'Check out')).toBeDefined();
      expect(buttonNamed(fixture, 'Check in')).toBeDefined(); // D-29: never hidden
    });

    it('SecondCheckIn_ShowsTheExactDuplicateMessage', () => {
      const fixture = create(todayAttendance({ record: myRecord() }));
      const checkIn = buttonNamed(fixture, 'Check in')!;
      expect(checkIn.hasAttribute('mat-stroked-button')).toBeTrue(); // de-emphasized, still clickable
      checkIn.click();
      http.expectOne('/api/attendance/check-in').flush(problem(409, 'attendance.already_checked_in', DUPLICATE), {
        status: 409,
        statusText: 'Conflict',
      });
      fixture.detectChanges();

      expect(result(fixture)).toBe(DUPLICATE);
      expect(notifications.error).not.toHaveBeenCalled();
    });

    it('AfterTheWindow_TheButtonStillCallsTheApiAndShowsTheExactWindowMessage', () => {
      const fixture = create(
        todayAttendance({
          windowState: 'Closed',
          serverTimeLocal: '2026-11-30T09:15:00',
          serverTimeUtc: '2026-11-30T05:15:00Z',
        }),
      );
      expect(text(fixture)).toContain('Closed');
      buttonNamed(fixture, 'Check in')!.click();
      http.expectOne('/api/attendance/check-in').flush(problem(422, 'attendance.outside_window', OUTSIDE_WINDOW), {
        status: 422,
        statusText: 'Unprocessable Entity',
      });
      fixture.detectChanges();

      expect(result(fixture)).toBe(OUTSIDE_WINDOW);
    });

    it('InactiveAccount_ShowsTheExactInactiveMessage', () => {
      const fixture = create();
      buttonNamed(fixture, 'Check in')!.click();
      http.expectOne('/api/attendance/check-in').flush(problem(403, 'account.inactive', INACTIVE), {
        status: 403,
        statusText: 'Forbidden',
      });
      fixture.detectChanges();

      expect(result(fixture)).toBe(INACTIVE);
    });

    it('CheckOut_ShowsTheWorkedTimeMessage', () => {
      const fixture = create(todayAttendance({ record: myRecord() }));
      buttonNamed(fixture, 'Check out')!.click();
      http.expectOne('/api/attendance/check-out').flush({
        message: 'Checked out at 5:04 PM. You worked 9h 4m today.',
        record: myRecord({ checkOutLocal: '17:04' }),
      });
      fixture.detectChanges();

      expect(result(fixture)).toContain('You worked 9h 4m today.');
      http.expectOne('/api/me/attendance/today').flush(todayAttendance());
      http.expectOne((req) => req.url === '/api/me/attendance/weekly-summary').flush(weeklySummary());
    });

    const RESYNC_MS = 5 * 60 * 1000;

    function clock(fixture: ComponentFixture<unknown>): string {
      return (fixture.nativeElement as HTMLElement).querySelector('.clock .time')?.textContent?.trim() ?? '';
    }

    function serverError() {
      return [problem(500, 'server.error', 'Unavailable.'), { status: 500, statusText: 'Server Error' }] as const;
    }

    it('BackgroundResyncFails_TheClockKeepsGoingForwardAndRetriesLater', fakeAsync(() => {
      const fixture = create(); // server time 08:00:00
      tick(RESYNC_MS + 1000);
      fixture.detectChanges();
      const resync = http.expectOne('/api/me/attendance/today');

      // While the re-read is in flight, the next ticks don't start another one.
      tick(1000);
      fixture.detectChanges();
      http.expectNone('/api/me/attendance/today');

      resync.flush(...serverError());
      fixture.detectChanges();
      expect(clock(fixture)).toBe('08:05:02');
      tick(1000);
      fixture.detectChanges();
      expect(clock(fixture)).toBe('08:05:03'); // never jumps back

      // Retried after half the interval, from the last attempt.
      tick(RESYNC_MS / 2 - 2000);
      fixture.detectChanges();
      http.expectNone('/api/me/attendance/today');
      tick(2000);
      fixture.detectChanges();
      http
        .expectOne('/api/me/attendance/today')
        .flush(todayAttendance({ serverTimeLocal: '2026-11-30T08:07:33', serverTimeUtc: '2026-11-30T04:07:33Z' }));
      fixture.detectChanges();
      expect(clock(fixture)).toBe('08:07:33');
      fixture.destroy();
    }));

    it('BusinessDayRollover_ReloadsOnceEvenWhenTheReloadFails', fakeAsync(() => {
      const fixture = create(
        todayAttendance({
          serverTimeLocal: '2026-11-30T23:59:58',
          serverTimeUtc: '2026-11-30T19:59:58Z',
          windowState: 'Closed',
        }),
      );
      tick(3000); // 00:00:01 on the next business day
      fixture.detectChanges();
      http.expectOne('/api/me/attendance/today').flush(...serverError());
      http.expectOne((req) => req.url === '/api/me/attendance/weekly-summary').flush(weeklySummary());
      fixture.detectChanges();
      expect(text(fixture)).toContain("Couldn't load today's attendance");

      // The date still differs, but the reload is not repeated every second; Retry is the user's call.
      for (let second = 0; second < 5; second++) {
        tick(1000);
        fixture.detectChanges();
      }
      http.expectNone('/api/me/attendance/today');
      fixture.destroy();
    }));
  });

  describe('MyAttendanceComponent (week navigation)', () => {
    function weekRequest(): TestRequest {
      return http.expectOne((req) => req.url === '/api/me/attendance/weekly-summary');
    }

    it('StartsOnTheCurrentWeekAndCannotGoForward', () => {
      const fixture = TestBed.createComponent(MyAttendanceComponent);
      fixture.detectChanges();
      const first = weekRequest();
      expect(first.request.params.has('weekStart')).toBeFalse();
      first.flush(weeklySummary('2026-11-30'));
      fixture.detectChanges();

      expect(text(fixture)).toContain('This week');
      expect(
        (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('[aria-label="Next week"]')!.disabled,
      ).toBeTrue();
    });

    it('PreviousThenNext_ReturnsToTheCurrentWeek', () => {
      const fixture = TestBed.createComponent(MyAttendanceComponent);
      const host = fixture.nativeElement as HTMLElement;
      fixture.detectChanges();
      weekRequest().flush(weeklySummary('2026-11-30'));
      fixture.detectChanges();

      host.querySelector<HTMLButtonElement>('[aria-label="Previous week"]')!.click();
      fixture.detectChanges();
      const previous = weekRequest();
      expect(previous.request.params.get('weekStart')).toBe('2026-11-23');
      previous.flush(weeklySummary('2026-11-23', { totalWorkedMinutes: 2460, daysPresent: 5 }));
      fixture.detectChanges();
      expect(text(fixture)).toContain('41h');
      expect(text(fixture)).not.toContain('This week');

      host.querySelector<HTMLButtonElement>('[aria-label="Next week"]')!.click();
      fixture.detectChanges();
      const next = weekRequest();
      expect(next.request.params.has('weekStart')).toBeFalse();
      next.flush(weeklySummary('2026-11-30'));
    });

    it('Handset_ShowsDayCards', () => {
      breakpoints.isHandset.set(true);
      const fixture = TestBed.createComponent(MyAttendanceComponent);
      fixture.detectChanges();
      weekRequest().flush(weeklySummary('2026-11-30', { missingCheckOutCount: 1 }));
      fixture.detectChanges();

      expect((fixture.nativeElement as HTMLElement).querySelectorAll('.day-cards > li').length).toBe(7);
      expect(text(fixture)).toContain('count as 0 hours until an administrator corrects them');
    });
  });

  describe('ProfileComponent', () => {
    const profile: MyProfile = {
      employeeId: 'e1',
      employeeNumber: 'EMP-00002',
      firstName: 'Layla',
      lastName: 'Haddad',
      fullName: 'Layla Haddad',
      email: 'layla@example.com',
      phoneNumber: '+971501234567',
      maskedNationalId: '••••••••4567',
      dateOfBirth: '1995-03-14',
      age: 31,
      hasSignature: false,
      canUploadSignature: true,
    };

    it('ShowsMaskedNationalIdAgeAndTheSignatureCapture', () => {
      const fixture = TestBed.createComponent(ProfileComponent);
      fixture.detectChanges();
      http.expectOne('/api/me/profile').flush(profile);
      fixture.detectChanges();

      expect(text(fixture)).toContain('••••••••4567');
      expect(text(fixture)).toContain('31 years');
      expect((fixture.nativeElement as HTMLElement).querySelector('app-signature-capture')).not.toBeNull();
    });

    it('WithASignature_ShowsItAndPointsToTheAdministrator', () => {
      const fixture = TestBed.createComponent(ProfileComponent);
      fixture.detectChanges();
      http.expectOne('/api/me/profile').flush({ ...profile, hasSignature: true, canUploadSignature: false });
      fixture.detectChanges();
      http.expectOne('/api/me/signature').flush(new Blob(['png'], { type: 'image/png' }));
      fixture.detectChanges();

      expect(text(fixture)).toContain('Contact the administrator to change it.');
      expect((fixture.nativeElement as HTMLElement).querySelector('app-signature-capture')).toBeNull();
    });
  });

  describe('SignatureCaptureComponent', () => {
    function choose(fixture: ComponentFixture<unknown>, file: File): void {
      const input = (fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>('input[type="file"]')!;
      const transfer = new DataTransfer();
      transfer.items.add(file);
      input.files = transfer.files;
      input.dispatchEvent(new Event('change'));
      fixture.detectChanges();
    }

    it('WrongTypeOrTooLarge_IsRejectedBeforeUploading', () => {
      const fixture = TestBed.createComponent(SignatureCaptureComponent);
      fixture.detectChanges();

      choose(fixture, new File(['GIF89a'], 'sig.gif', { type: 'image/gif' }));
      expect(text(fixture)).toContain('Signature must be a PNG or JPEG image.');

      choose(fixture, new File([new Uint8Array(1024 * 1024 + 1)], 'big.png', { type: 'image/png' }));
      expect(text(fixture)).toContain('Signature must be 1 MB or smaller.');
      expect(buttonNamed(fixture, 'Save signature')!.disabled).toBeTrue();
      http.expectNone('/api/me/signature');
    });

    it('ValidFile_IsPreviewedAndUploadedAsMultipart', () => {
      const fixture = TestBed.createComponent(SignatureCaptureComponent);
      let saved = false;
      fixture.componentInstance.saved.subscribe(() => (saved = true));
      fixture.detectChanges();

      choose(fixture, new File(['png-bytes'], 'sig.png', { type: 'image/png' }));
      expect((fixture.nativeElement as HTMLElement).querySelector('img.preview')).not.toBeNull();
      buttonNamed(fixture, 'Save signature')!.click();

      const request = http.expectOne('/api/me/signature');
      expect(request.request.body instanceof FormData).toBeTrue();
      expect((request.request.body as FormData).get('file')).toEqual(jasmine.any(File));
      request.flush({ hasSignature: true, updatedAtUtc: '2026-11-30T08:00:00Z' });

      expect(saved).toBeTrue();
      expect(notifications.success).toHaveBeenCalledWith('Your signature was saved.');
    });

    it('SignatureAlreadyOnFile_ShowsTheServerMessage', () => {
      const fixture = TestBed.createComponent(SignatureCaptureComponent);
      fixture.detectChanges();
      choose(fixture, new File(['png-bytes'], 'sig.png', { type: 'image/png' }));
      buttonNamed(fixture, 'Save signature')!.click();

      const message = 'A signature is already on file. Contact the administrator to change it.';
      http.expectOne('/api/me/signature').flush(problem(409, 'signature.already_exists', message), {
        status: 409,
        statusText: 'Conflict',
      });
      fixture.detectChanges();

      expect((fixture.nativeElement as HTMLElement).querySelector('[role="alert"]')?.textContent).toContain(message);
    });
  });
});
