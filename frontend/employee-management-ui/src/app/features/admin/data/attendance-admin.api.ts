import { HttpClient, HttpContext, HttpResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';

import { inlineErrors } from '../../../core/http/http-context.tokens';
import {
  AttendanceRecord,
  AttendanceStatus,
  CorrectAttendanceRequest,
  DailyAttendanceRow,
  DailyBoardStatus,
  DateOnlyString,
  EmployeeWeeklySummary,
  PagedResult,
  SortDirection,
} from '../../../core/models/api.models';
import { toHttpParams } from '../../../shared/utils/http-params';

/** Daily board filters; no date means the server's business today (PLAN D-34). */
export interface DailyBoardQuery {
  date?: DateOnlyString | null;
  status?: DailyBoardStatus | null;
  search?: string | null;
  page?: number;
  pageSize?: number;
}

/** History filters, shared with the export (PLAN §7.5). */
export interface AttendanceHistoryFilters {
  from?: DateOnlyString | null;
  to?: DateOnlyString | null;
  employeeId?: string | null;
  status?: AttendanceStatus | null;
  search?: string | null;
  sortBy?: AttendanceSortField | null;
  sortDirection?: SortDirection | null;
}

export interface AttendanceHistoryQuery extends AttendanceHistoryFilters {
  page?: number;
  pageSize?: number;
}

export type ExportFormat = 'csv' | 'xlsx';

export interface WeeklySummaryQuery {
  /** Any date in the week (D-34). */
  weekStart?: DateOnlyString | null;
  search?: string | null;
  page?: number;
  pageSize?: number;
}

/** Sort keys the API accepts for history and export (whitelist, D-34). */
export const ATTENDANCE_SORT_FIELDS = [
  'attendanceDate',
  'employeeNumber',
  'employeeName',
  'checkInAtUtc',
  'workedMinutes',
  'status',
] as const;
export type AttendanceSortField = (typeof ATTENDANCE_SORT_FIELDS)[number];

/** Admin attendance endpoints (PLAN §6.2). */
@Injectable({ providedIn: 'root' })
export class AttendanceAdminApi {
  private readonly http = inject(HttpClient);
  private readonly base = '/api/attendance';

  daily(query: DailyBoardQuery, context?: HttpContext): Observable<PagedResult<DailyAttendanceRow>> {
    const { date, ...filters } = query;
    return date
      ? this.http.get<PagedResult<DailyAttendanceRow>>(`${this.base}/daily`, {
          params: toHttpParams({ date, ...filters }),
          context,
        })
      : this.http.get<PagedResult<DailyAttendanceRow>>(`${this.base}/today`, {
          params: toHttpParams(filters),
          context,
        });
  }

  history(query: AttendanceHistoryQuery, context?: HttpContext): Observable<PagedResult<AttendanceRecord>> {
    return this.http.get<PagedResult<AttendanceRecord>>(`${this.base}/history`, {
      params: toHttpParams(query),
      context,
    });
  }

  weeklySummary(query: WeeklySummaryQuery, context?: HttpContext): Observable<PagedResult<EmployeeWeeklySummary>> {
    return this.http.get<PagedResult<EmployeeWeeklySummary>>(`${this.base}/weekly-summary`, {
      params: toHttpParams(query),
      context,
    });
  }

  /** The file as a blob response; the caller saves it with the server's Content-Disposition file name. */
  export(filters: AttendanceHistoryFilters, format: ExportFormat): Observable<HttpResponse<Blob>> {
    return this.http.get(`${this.base}/export`, {
      params: toHttpParams({ ...filters, format }),
      responseType: 'blob',
      observe: 'response',
    });
  }

  correct(id: string, request: CorrectAttendanceRequest): Observable<AttendanceRecord> {
    return this.http.put<AttendanceRecord>(`${this.base}/${encodeURIComponent(id)}`, request, {
      context: inlineErrors(),
    });
  }
}
