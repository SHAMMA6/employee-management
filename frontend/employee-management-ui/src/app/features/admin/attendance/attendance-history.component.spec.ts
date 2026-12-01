import { HttpHeaders, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNativeDateAdapter } from '@angular/material/core';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { provideRouter } from '@angular/router';

import { BreakpointService } from '../../../core/services/breakpoint.service';
import { DemoClockService } from '../../../core/services/demo-clock.service';
import { NotificationService } from '../../../core/services/notification.service';
import { addDays, toDateOnly } from '../../../shared/utils/date-only';
import { attendanceRecord, fakeBreakpoints, paged } from '../../../testing/admin-fixtures';
import { AttendanceHistoryComponent } from './attendance-history.component';

describe('AttendanceHistoryComponent', () => {
  let fixture: ComponentFixture<AttendanceHistoryComponent>;
  let http: HttpTestingController;
  let notifications: jasmine.SpyObj<NotificationService>;

  beforeEach(() => {
    notifications = jasmine.createSpyObj<NotificationService>('NotificationService', ['success', 'error', 'info']);
    TestBed.configureTestingModule({
      imports: [AttendanceHistoryComponent],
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

  function create(employeeId?: string): void {
    fixture = TestBed.createComponent(AttendanceHistoryComponent);
    if (employeeId) {
      fixture.componentRef.setInput('initialEmployeeId', employeeId);
      fixture.componentRef.setInput('initialEmployeeName', 'Layla Haddad (EMP-00002)');
    }
    fixture.detectChanges();
  }

  function historyRequest(): TestRequest {
    return http.expectOne((req) => req.url === '/api/attendance/history');
  }

  function element(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function button(label: string): HTMLButtonElement {
    return Array.from(element().querySelectorAll<HTMLButtonElement>('button')).find((b) =>
      b.textContent?.includes(label),
    )!;
  }

  const today = toDateOnly(new Date());
  const from = addDays(today, -29);

  it('DefaultQuery_IsTheLast30DaysNewestFirst', () => {
    create();
    const params = historyRequest().request.params;
    expect(params.get('from')).toBe(from);
    expect(params.get('to')).toBe(today);
    expect(params.get('sortBy')).toBe('attendanceDate');
    expect(params.get('sortDirection')).toBe('desc');
    expect(params.has('employeeId')).toBeFalse();
  });

  function moveServerClockTo(localTime: string): void {
    TestBed.inject(DemoClockService).state.set({
      isActive: true,
      localTime,
      timeZoneId: 'Asia/Dubai',
      receivedAtMs: Date.now(),
    });
  }

  it('DemoClockKnown_DefaultRangeEndsOnTheServerBusinessDate', () => {
    moveServerClockTo('2031-02-10T08:00:00');
    create();
    const params = historyRequest().request.params;
    expect(params.get('from')).toBe('2031-01-12');
    expect(params.get('to')).toBe('2031-02-10');
  });

  it('BusinessDateArrivesAfterOpening_AnUntouchedDefaultRangeFollowsIt', () => {
    create();
    historyRequest().flush(paged([]));

    moveServerClockTo('2031-02-10T08:00:00');
    fixture.detectChanges();

    const params = historyRequest().request.params;
    expect(params.get('from')).toBe('2031-01-12');
    expect(params.get('to')).toBe('2031-02-10');
    expect(params.get('page')).toBe('1');
  });

  it('BusinessDateArrivesAfterOpening_ADeepLinkWithoutRangeIsKept', () => {
    create('e1');
    historyRequest().flush(paged([]));

    moveServerClockTo('2031-02-10T08:00:00');
    fixture.detectChanges();

    http.expectNone((req) => req.url === '/api/attendance/history');
    const query = (fixture.componentInstance as unknown as { query(): { from: unknown; to: unknown } }).query();
    expect(query.from).toBeNull();
    expect(query.to).toBeNull();
  });

  it('DeepLinkFromEmployeeDetails_ShowsThatEmployeesWholeHistory', () => {
    create('e1');
    const params = historyRequest().request.params;
    expect(params.get('employeeId')).toBe('e1');
    expect(params.has('from')).toBeFalse();
    expect(params.has('to')).toBeFalse();
  });

  it('Rows_ShowStatusAndMissingCheckOutFlags', () => {
    create();
    historyRequest().flush(
      paged([
        attendanceRecord(),
        attendanceRecord({
          id: 'a2',
          status: 'Late',
          checkOutLocal: null,
          workedMinutes: null,
          isCheckOutMissing: true,
        }),
      ]),
    );
    fixture.detectChanges();

    expect(element().querySelectorAll('tr[mat-row]').length).toBe(2);
    expect(element().textContent).toContain('9h 2m');
    expect(element().textContent).toContain('Late');
    expect(element().textContent).toContain('Missing check-out');
  });

  it('ExportCsv_SendsTheHistoryFiltersAndSavesWithTheServerFileName', () => {
    create();
    historyRequest().flush(paged([attendanceRecord()]));
    fixture.detectChanges();

    const clicked: string[] = [];
    spyOn(HTMLAnchorElement.prototype, 'click').and.callFake(function (this: HTMLAnchorElement) {
      clicked.push(this.download);
    });

    button('Export CSV').click();
    const exportRequest = http.expectOne((req) => req.url === '/api/attendance/export');
    expect(exportRequest.request.responseType).toBe('blob');
    expect(exportRequest.request.params.get('format')).toBe('csv');
    expect(exportRequest.request.params.get('from')).toBe(from);
    expect(exportRequest.request.params.get('to')).toBe(today);
    expect(exportRequest.request.params.get('sortBy')).toBe('attendanceDate');
    expect(exportRequest.request.params.has('page')).toBeFalse();

    exportRequest.flush(new Blob(['﻿Employee No'], { type: 'text/csv' }), {
      headers: new HttpHeaders({
        'Content-Disposition': 'attachment; filename="attendance_20261101_20261130.csv"',
      }),
    });

    expect(clicked).toEqual(['attendance_20261101_20261130.csv']);
    expect(notifications.success).toHaveBeenCalledWith('Exported attendance_20261101_20261130.csv.');
  });

  it('ExportExcel_RequestsXlsx', () => {
    create();
    historyRequest().flush(paged([attendanceRecord()]));
    fixture.detectChanges();
    spyOn(HTMLAnchorElement.prototype, 'click');

    button('Export Excel').click();
    const exportRequest = http.expectOne((req) => req.url === '/api/attendance/export');
    expect(exportRequest.request.params.get('format')).toBe('xlsx');
    exportRequest.flush(new Blob(['xlsx']));
  });

  it('WithoutADateRange_ExportIsDisabled', () => {
    create('e1');
    historyRequest().flush(paged([attendanceRecord()]));
    fixture.detectChanges();

    expect(button('Export CSV').disabled).toBeTrue();
    expect(button('Export Excel').disabled).toBeTrue();
  });
});
