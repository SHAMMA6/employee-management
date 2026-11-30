import { HttpClient, HttpContext } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';

import { inlineErrors } from '../../../core/http/http-context.tokens';
import {
  AttendanceActionResponse,
  DateOnlyString,
  MyProfile,
  SignatureInfo,
  TodayAttendance,
  WeeklySummary,
} from '../../../core/models/api.models';
import { toHttpParams } from '../../../shared/utils/http-params';

/**
 * Self-service endpoints (PLAN §6.2). None of them sends an employee ID: the API takes it from the token only (S3,
 * IDOR prevention), and check-in/out never send a time (S12).
 */
@Injectable({ providedIn: 'root' })
export class MeApi {
  private readonly http = inject(HttpClient);

  readonly signatureUrl = '/api/me/signature';

  profile(context?: HttpContext): Observable<MyProfile> {
    return this.http.get<MyProfile>('/api/me/profile', { context });
  }

  today(context?: HttpContext): Observable<TodayAttendance> {
    return this.http.get<TodayAttendance>('/api/me/attendance/today', { context });
  }

  /** Any date in the week (D-34); no date = the current business week. */
  weeklySummary(weekStart: DateOnlyString | null, context?: HttpContext): Observable<WeeklySummary> {
    return this.http.get<WeeklySummary>('/api/me/attendance/weekly-summary', {
      params: toHttpParams({ weekStart }),
      context,
    });
  }

  /** Errors are shown verbatim by the check-in card (D-29), so they never toast. */
  checkIn(): Observable<AttendanceActionResponse> {
    return this.http.post<AttendanceActionResponse>('/api/attendance/check-in', null, { context: inlineErrors() });
  }

  checkOut(): Observable<AttendanceActionResponse> {
    return this.http.post<AttendanceActionResponse>('/api/attendance/check-out', null, { context: inlineErrors() });
  }

  uploadSignature(file: File): Observable<SignatureInfo> {
    const body = new FormData();
    body.append('file', file, file.name);
    return this.http.post<SignatureInfo>(this.signatureUrl, body, { context: inlineErrors() });
  }
}
