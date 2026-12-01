import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideNativeDateAdapter } from '@angular/material/core';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { provideRouter } from '@angular/router';

import { AuditLogItem, DashboardSummary } from '../../core/models/api.models';
import { BreakpointService } from '../../core/services/breakpoint.service';
import { DemoClockService } from '../../core/services/demo-clock.service';
import { NotificationService } from '../../core/services/notification.service';
import { employeeDetails, fakeBreakpoints, paged } from '../../testing/admin-fixtures';
import { DailyBoardComponent } from './attendance/daily-board.component';
import { WeeklySummaryComponent } from './attendance/weekly-summary.component';
import { AuditLogComponent } from './audit-logs/audit-log.component';
import { AVERAGE_HOURS_FORMULA, DashboardComponent } from './dashboard/dashboard.component';
import { EmployeeDetailsComponent } from './employees/employee-details.component';

describe('admin screens', () => {
  let http: HttpTestingController;
  let notifications: jasmine.SpyObj<NotificationService>;

  beforeEach(() => {
    notifications = jasmine.createSpyObj<NotificationService>('NotificationService', ['success', 'error', 'info']);
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideNoopAnimations(),
        provideNativeDateAdapter(),
        { provide: BreakpointService, useValue: fakeBreakpoints(false).service },
        { provide: NotificationService, useValue: notifications },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  describe('DashboardComponent', () => {
    const summary: DashboardSummary = {
      businessDate: '2026-11-30',
      weekStart: '2026-11-30',
      totalActiveEmployees: 12,
      checkedInToday: 9,
      notCheckedInToday: 3,
      lateArrivalsToday: 2,
      attendanceRecordsThisWeek: 9,
      averageWeeklyWorkedHours: 7.46,
      missingCheckOutsLast7Days: 1,
      trend: [
        { weekStart: '2026-11-23', attendanceCount: 50, lateCount: 6, totalWorkedHours: 401.5 },
        { weekStart: '2026-11-30', attendanceCount: 9, lateCount: 2, totalWorkedHours: 0 },
      ],
    };

    it('ShowsTheSixSpecKpisPlusMissingCheckOuts_WithTheAverageFormula', () => {
      const fixture = TestBed.createComponent(DashboardComponent);
      fixture.detectChanges();
      http.expectOne('/api/dashboard/summary').flush(summary);
      http.expectOne((req) => req.url === '/api/attendance/today').flush(paged([]));
      fixture.detectChanges();

      const cards = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('app-stat-card'));
      const kpis = cards.map(
        (card) =>
          `${card.querySelector('.value')?.textContent?.trim()} · ${card.querySelector('.label')?.childNodes[0]?.textContent?.trim()}`,
      );
      expect(kpis).toEqual([
        '12 · Active employees',
        '9 · Checked in today',
        '3 · Not checked in today',
        '2 · Late arrivals today',
        '9 · Attendance records this week',
        '7.5 h · Average weekly working hours',
        '1 · Missing check-outs (last 7 days)',
      ]);
      // The formula hint is a focusable button announced with its text (WCAG: no focusable aria-hidden icons).
      expect(cards[5].querySelector(`[aria-label="${AVERAGE_HOURS_FORMULA}"]`)?.tagName).toBe('BUTTON');
      expect((fixture.nativeElement as HTMLElement).querySelector('app-trends-chart canvas')).not.toBeNull();
    });

    it('Failure_ShowsTheErrorPanel', () => {
      const fixture = TestBed.createComponent(DashboardComponent);
      fixture.detectChanges();
      http.expectOne('/api/dashboard/summary').flush({ detail: 'Unavailable.' }, { status: 500, statusText: 'Error' });
      http.expectOne((req) => req.url === '/api/attendance/today').flush(paged([]));
      fixture.detectChanges();

      expect((fixture.nativeElement as HTMLElement).querySelector('app-error-panel')?.textContent).toContain(
        'Unavailable.',
      );
    });
  });

  describe('DailyBoardComponent', () => {
    it('NoDate_UsesTodayAndTheStatusFilterIsSentAsIs', () => {
      const fixture = TestBed.createComponent(DailyBoardComponent);
      fixture.detectChanges();
      http
        .expectOne((req) => req.url === '/api/attendance/today')
        .flush(
          paged([
            {
              employeeId: 'e1',
              employeeNumber: 'EMP-00002',
              fullName: 'Layla Haddad',
              status: 'Late',
              attendanceId: 'a1',
              checkInLocal: '08:45',
              checkOutLocal: null,
              workedMinutes: null,
              isCheckOutMissing: false,
            },
          ]),
        );
      fixture.detectChanges();
      expect((fixture.nativeElement as HTMLElement).textContent).toContain('Layla Haddad');
      expect((fixture.nativeElement as HTMLElement).textContent).toContain('08:45');

      (fixture.componentInstance as unknown as { onStatus(s: string): void }).onStatus('NotCheckedIn');
      fixture.detectChanges();
      const request = http.expectOne((req) => req.url === '/api/attendance/today');
      expect(request.request.params.get('status')).toBe('NotCheckedIn');
      expect(request.request.params.get('page')).toBe('1');
      request.flush(paged([]));
    });

    it('DemoClockMoved_ThePickerAllowsTheSimulatedBusinessDate', () => {
      const clock = TestBed.inject(DemoClockService);
      const fixture = TestBed.createComponent(DailyBoardComponent);
      fixture.detectChanges();
      http.expectOne((req) => req.url === '/api/attendance/today').flush(paged([]));
      const maxDate = () => (fixture.componentInstance as unknown as { maxDate(): Date }).maxDate();
      // Until the server's clock is known, the browser's today is the fallback.
      const browserToday = new Date();
      expect(maxDate()).toEqual(new Date(browserToday.getFullYear(), browserToday.getMonth(), browserToday.getDate()));

      clock.state.set(simulatedClock('2031-02-10T08:00:00'));

      expect(maxDate()).toEqual(new Date(2031, 1, 10));
    });
  });

  describe('WeeklySummaryComponent', () => {
    it('PreviousWeek_StepsBackFromTheServerBusinessDateNotTheBrowserDate', () => {
      TestBed.inject(DemoClockService).state.set(simulatedClock('2031-02-10T08:00:00'));
      const fixture = TestBed.createComponent(WeeklySummaryComponent);
      fixture.detectChanges();
      http.expectOne((req) => req.url === '/api/attendance/weekly-summary').flush(paged([]));
      fixture.detectChanges();

      (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('[aria-label="Previous week"]')!.click();
      fixture.detectChanges();

      const request = http.expectOne((req) => req.url === '/api/attendance/weekly-summary');
      expect(request.request.params.get('weekStart')).toBe('2031-02-03');
      request.flush(paged([]));
    });
  });

  describe('EmployeeDetailsComponent', () => {
    function create() {
      const fixture = TestBed.createComponent(EmployeeDetailsComponent);
      fixture.componentRef.setInput('id', 'e1');
      fixture.detectChanges();
      return fixture;
    }

    it('ShowsTheMaskedNationalIdAndAgeButNeverTheFullValue', () => {
      const fixture = create();
      http.expectOne('/api/employees/e1').flush(employeeDetails());
      http.expectOne((req) => req.url === '/api/attendance/history').flush(paged([]));
      fixture.detectChanges();

      const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
      expect(text).toContain('••••••••4567');
      expect(text).toContain('31 years');
      expect(text).not.toContain('784199512344567');
    });

    it('RecentAttendance_IsRequestedForThisEmployeeNewestFirst', () => {
      create();
      http.expectOne('/api/employees/e1').flush(employeeDetails());
      const request = http.expectOne((req) => req.url === '/api/attendance/history');
      expect(request.request.params.get('employeeId')).toBe('e1');
      expect(request.request.params.get('sortDirection')).toBe('desc');
      expect(request.request.params.get('pageSize')).toBe('5');
      request.flush(paged([]));
    });

    it('UnknownEmployee_ShowsANotFoundMessage', () => {
      const fixture = create();
      http.expectOne('/api/employees/e1').flush(null, { status: 404, statusText: 'Not Found' });
      http.expectOne((req) => req.url === '/api/attendance/history').flush(paged([]));
      fixture.detectChanges();

      expect((fixture.nativeElement as HTMLElement).textContent).toContain('does not exist or was deleted');
    });

    it('WrongFileType_IsRejectedBeforeUploading', () => {
      const fixture = create();
      http.expectOne('/api/employees/e1').flush(employeeDetails());
      http.expectOne((req) => req.url === '/api/attendance/history').flush(paged([]));
      fixture.detectChanges();

      const input = (fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>('input[type="file"]')!;
      const transfer = new DataTransfer();
      transfer.items.add(new File(['GIF89a'], 'sig.gif', { type: 'image/gif' }));
      input.files = transfer.files;
      input.dispatchEvent(new Event('change'));
      fixture.detectChanges();

      expect((fixture.nativeElement as HTMLElement).querySelector('[role="alert"]')?.textContent).toContain(
        'Signature must be a PNG or JPEG image.',
      );
      http.expectNone('/api/employees/e1/signature');
    });
  });

  describe('AuditLogComponent', () => {
    const entry: AuditLogItem = {
      id: 7,
      userId: 'u1',
      userName: 'admin',
      action: 'Updated',
      entityName: 'Employee',
      entityId: 'e1',
      changes: [
        { field: 'NationalId', oldValue: '••••••••1111', newValue: '••••••••2222' },
        { field: 'PhoneNumber', oldValue: null, newValue: '+971501234567' },
      ],
      ipAddress: '10.0.0.5',
      createdAtUtc: '2026-11-30T05:00:00Z',
    };

    it('EntriesExpandIntoAFieldLevelDiff', () => {
      const fixture = TestBed.createComponent(AuditLogComponent);
      fixture.detectChanges();
      http.expectOne((req) => req.url === '/api/audit-logs').flush(paged([entry]));
      fixture.detectChanges();

      const host = fixture.nativeElement as HTMLElement;
      expect(host.textContent).toContain('Updated');
      expect(host.textContent).toContain('admin');
      host.querySelector<HTMLElement>('mat-expansion-panel-header')!.click();
      fixture.detectChanges();

      const rows = Array.from(host.querySelectorAll('table.diff tbody tr')).map((row) =>
        Array.from(row.querySelectorAll('th, td')).map((cell) => cell.textContent?.trim()),
      );
      expect(rows).toEqual([
        ['National ID', '••••••••1111', '••••••••2222'],
        ['Phone number', '—', '+971501234567'],
      ]);
    });

    it('ActionFilter_IsSentToTheApi', () => {
      const fixture = TestBed.createComponent(AuditLogComponent);
      fixture.detectChanges();
      http.expectOne((req) => req.url === '/api/audit-logs').flush(paged([]));

      (fixture.componentInstance as unknown as { onAction(a: string): void }).onAction('Deleted');
      fixture.detectChanges();
      const request = http.expectOne((req) => req.url === '/api/audit-logs');
      expect(request.request.params.get('action')).toBe('Deleted');
      request.flush(paged([]));
    });
  });
});

function simulatedClock(localTime: string) {
  return { isActive: true, localTime, timeZoneId: 'Asia/Dubai', receivedAtMs: Date.now() };
}
