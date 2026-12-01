import { HttpClient, HttpErrorResponse, HttpStatusCode } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { catchError, concatMap, map, Observable, of, tap, throwError } from 'rxjs';

import { AuthService } from '../auth/auth.service';
import { backgroundRequest, inlineErrors } from '../http/http-context.tokens';
import { parseDateOnly } from '../../shared/utils/date-only';
import { DateOnlyString, DemoClockResponse, SetDemoClockRequest, TodayAttendance } from '../models/api.models';

export interface DemoClockState {
  isActive: boolean;
  /** Business-local time when it was read, 'yyyy-MM-ddTHH:mm:ss'. */
  localTime: string;
  timeZoneId: string;
  /** Browser timestamp (ms) when `localTime` was read; only the elapsed time is used, never the browser's clock. */
  receivedAtMs: number;
}

/**
 * Demo clock (PLAN D-23, Development/Demo only). Admins read and change it through /api/dev/clock, which only exists
 * when the server enables it (404 otherwise). Employees learn whether it is active from /api/me/attendance/today.
 */
@Injectable({ providedIn: 'root' })
export class DemoClockService {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);

  readonly state = signal<DemoClockState | null>(null);
  /** True when the server exposes the demo-clock endpoint to this admin. */
  readonly toolsAvailable = signal(false);
  readonly isActive = computed(() => this.state()?.isActive ?? false);
  /** Bumped after this app changes the server clock, so time-dependent screens can reload. */
  readonly changes = signal(0);
  /**
   * The server's business date ('yyyy-MM-dd') from the last clock reading, or null before the first reading or when
   * the server doesn't expose its clock to this user. The shell re-reads the clock every minute, so this follows the
   * demo clock and the business-day rollover.
   */
  readonly businessDate = computed<DateOnlyString | null>(() => {
    const state = this.state();
    return state ? currentServerLocalTime(state, Date.now()).date || null : null;
  });

  /**
   * The business date as a local-midnight Date (date pickers, default ranges). Falls back to the browser's today only
   * while the server's clock is unknown; the server still validates every date.
   */
  businessToday(): Date {
    const date = parseDateOnly(this.businessDate());
    if (date) {
      return date;
    }
    const now = new Date();
    return new Date(now.getFullYear(), now.getMonth(), now.getDate());
  }

  /** Reads the current clock state quietly (no toast, no progress bar). */
  sync(): Observable<void> {
    if (this.auth.isAdmin()) {
      return this.http.get<DemoClockResponse>('/api/dev/clock', { context: backgroundRequest() }).pipe(
        tap((response) => {
          this.toolsAvailable.set(true);
          this.apply(response);
        }),
        map(() => undefined),
        catchError((error: unknown) => {
          if (error instanceof HttpErrorResponse && error.status === HttpStatusCode.NotFound) {
            this.toolsAvailable.set(false);
            this.state.set(null);
          }
          return of(undefined);
        }),
      );
    }

    if (this.auth.hasEmployeeProfile()) {
      return this.http.get<TodayAttendance>('/api/me/attendance/today', { context: backgroundRequest() }).pipe(
        tap((today) =>
          this.state.set({
            isActive: today.isDemoClock,
            localTime: today.serverTimeLocal,
            timeZoneId: today.timeZoneId,
            receivedAtMs: Date.now(),
          }),
        ),
        map(() => undefined),
        catchError(() => of(undefined)),
      );
    }

    return of(undefined);
  }

  set(request: SetDemoClockRequest): Observable<DemoClockResponse> {
    return this.afterChange(this.http.put<DemoClockResponse>('/api/dev/clock', request, { context: inlineErrors() }));
  }

  reset(): Observable<DemoClockResponse> {
    return this.afterChange(this.http.delete<DemoClockResponse>('/api/dev/clock', { context: inlineErrors() }));
  }

  /**
   * After the server clock moves, the current access token may be "not yet valid" or expired by the new time
   * (token lifetime uses the server clock, PLAN D-34), so the session is renewed right away.
   */
  private afterChange(request: Observable<DemoClockResponse>): Observable<DemoClockResponse> {
    return request.pipe(
      tap((response) => this.apply(response)),
      concatMap((response) =>
        this.auth.refresh().pipe(
          map(() => response),
          catchError((error: unknown) => {
            this.auth.expireSession();
            return throwError(() => error);
          }),
        ),
      ),
      tap(() => this.changes.update((count) => count + 1)),
    );
  }

  private apply(response: DemoClockResponse): void {
    this.state.set({
      isActive: response.isActive,
      localTime: response.simulatedLocalTime,
      timeZoneId: response.timeZoneId,
      receivedAtMs: Date.now(),
    });
  }
}

/**
 * The server's business-local time now, from a state read earlier plus the elapsed time. Returns parts for display.
 */
export function currentServerLocalTime(state: DemoClockState, nowMs: number): { date: string; time: string } {
  const match = /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2}):(\d{2})/.exec(state.localTime);
  if (!match) {
    return { date: '', time: state.localTime };
  }
  const [, y, mo, d, h, mi, s] = match.map(Number);
  const elapsed = Math.max(0, nowMs - state.receivedAtMs);
  const at = new Date(Date.UTC(y, mo - 1, d, h, mi, s) + elapsed);
  const pad = (value: number) => String(value).padStart(2, '0');
  return {
    date: `${at.getUTCFullYear()}-${pad(at.getUTCMonth() + 1)}-${pad(at.getUTCDate())}`,
    time: `${pad(at.getUTCHours())}:${pad(at.getUTCMinutes())}`,
  };
}
