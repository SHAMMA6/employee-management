import { HttpClient, HttpContext } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, finalize, firstValueFrom, map, Observable, of, shareReplay, tap } from 'rxjs';

import { SKIP_AUTH, SKIP_ERROR_TOAST, SKIP_LOADING } from '../http/http-context.tokens';
import { AuthResponse, ChangePasswordRequest, CurrentUser, LoginRequest, Role } from '../models/api.models';
import { NotificationService } from '../services/notification.service';

interface Session {
  accessToken: string;
  expiresAtUtc: string;
  user: CurrentUser;
}

export const SESSION_EXPIRED_MESSAGE = 'Your session has expired. Please sign in again.';

/**
 * Session state (PLAN D-20, S14). The access token lives only in this service's memory (a signal); the refresh
 * token is an HttpOnly cookie the browser sends to /api/auth. Nothing auth-related ever touches Web Storage.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly notifications = inject(NotificationService);

  private readonly session = signal<Session | null>(null);
  private refreshInFlight: Observable<AuthResponse> | null = null;

  readonly user = computed(() => this.session()?.user ?? null);
  readonly isAuthenticated = computed(() => this.session() !== null);
  readonly isAdmin = computed(() => this.hasRole('Admin'));
  readonly hasEmployeeProfile = computed(() => !!this.user()?.employeeId);
  readonly mustChangePassword = computed(() => this.user()?.mustChangePassword ?? false);

  /** The current access token, read by the auth interceptor. */
  accessToken(): string | null {
    return this.session()?.accessToken ?? null;
  }

  hasRole(role: Role): boolean {
    return this.user()?.roles.includes(role) ?? false;
  }

  /** Where a signed-in user lands: admins on the admin dashboard, employees on their own dashboard. */
  homeUrl(): string {
    if (!this.isAuthenticated()) {
      return '/login';
    }
    if (this.isAdmin()) {
      return '/admin/dashboard';
    }
    return this.hasEmployeeProfile() ? '/me/dashboard' : '/forbidden';
  }

  login(request: LoginRequest): Observable<CurrentUser> {
    return this.http
      .post<AuthResponse>('/api/auth/login', request, { context: authContext().set(SKIP_ERROR_TOAST, true) })
      .pipe(map((response) => this.startSession(response)));
  }

  /**
   * Exchanges the refresh cookie for a new session. Single-flight: concurrent callers (e.g. several requests that
   * got 401 at once) share one HTTP call, so the rotated cookie is never presented twice (which would trip reuse
   * detection and revoke the whole session).
   */
  refresh(): Observable<AuthResponse> {
    if (!this.refreshInFlight) {
      this.refreshInFlight = this.http
        .post<AuthResponse>('/api/auth/refresh-token', null, {
          context: authContext().set(SKIP_ERROR_TOAST, true).set(SKIP_LOADING, true),
        })
        .pipe(
          tap((response) => this.startSession(response)),
          finalize(() => (this.refreshInFlight = null)),
          shareReplay({ bufferSize: 1, refCount: false }),
        );
    }
    return this.refreshInFlight;
  }

  /** App initializer: restores the session after a page reload (no cookie → stays signed out). */
  restoreSession(): Promise<void> {
    return firstValueFrom(
      this.refresh().pipe(
        map(() => undefined),
        catchError(() => of(undefined)),
      ),
    );
  }

  changePassword(request: ChangePasswordRequest): Observable<CurrentUser> {
    return this.http
      .post<AuthResponse>('/api/auth/change-password', request, {
        context: new HttpContext().set(SKIP_ERROR_TOAST, true),
      })
      .pipe(map((response) => this.startSession(response)));
  }

  /** Signs out on the server (revokes the refresh-token family) and always clears the local session. */
  async logout(): Promise<void> {
    await firstValueFrom(
      this.http
        .post<void>('/api/auth/logout', null, { context: authContext().set(SKIP_ERROR_TOAST, true) })
        .pipe(catchError(() => of(undefined))),
    );
    this.session.set(null);
    await this.router.navigateByUrl('/login');
  }

  /**
   * The session can't be renewed (refresh failed, or the account was deactivated): clear it and send the user to
   * the login page, keeping where they were. Idempotent, so concurrent failures produce one toast.
   */
  expireSession(message = SESSION_EXPIRED_MESSAGE): void {
    if (this.session() === null) {
      return;
    }
    this.session.set(null);
    this.notifications.error(message);
    const returnUrl = this.router.url;
    void this.router.navigate(['/login'], {
      queryParams: returnUrl && returnUrl !== '/' && !returnUrl.startsWith('/login') ? { returnUrl } : {},
    });
  }

  private startSession(response: AuthResponse): CurrentUser {
    this.session.set({
      accessToken: response.accessToken,
      expiresAtUtc: response.accessTokenExpiresAtUtc,
      user: response.user,
    });
    return response.user;
  }
}

function authContext(): HttpContext {
  return new HttpContext().set(SKIP_AUTH, true);
}
