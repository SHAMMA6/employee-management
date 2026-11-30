import { HttpTestingController } from '@angular/common/http/testing';

import { AuthResponse, CurrentUser } from '../core/models/api.models';

export const ADMIN_USER: CurrentUser = {
  userId: '11111111-1111-1111-1111-111111111111',
  userName: 'admin',
  email: 'admin@example.com',
  displayName: 'System Admin',
  roles: ['Admin'],
  employeeId: '22222222-2222-2222-2222-222222222222',
  mustChangePassword: false,
};

export const EMPLOYEE_USER: CurrentUser = {
  userId: '33333333-3333-3333-3333-333333333333',
  userName: 'EMP-00002',
  email: 'layla@example.com',
  displayName: 'Layla Haddad',
  roles: ['Employee'],
  employeeId: '44444444-4444-4444-4444-444444444444',
  mustChangePassword: false,
};

export function authResponse(user: CurrentUser, accessToken = 'token-1'): AuthResponse {
  return { accessToken, accessTokenExpiresAtUtc: '2026-11-30T10:15:00Z', user };
}

/** Problem body as the API sends it (PLAN §6.5). */
export function problem(status: number, code: string, detail: string, errors?: Record<string, string[]>) {
  return {
    type: `https://httpstatuses.io/${status}`,
    title: 'Error',
    status,
    detail,
    code,
    traceId: '00-test',
    errors,
  };
}

/** Answers the pending login request with a session for `user`. */
export function flushLogin(http: HttpTestingController, user: CurrentUser, accessToken = 'token-1'): void {
  http.expectOne('/api/auth/login').flush(authResponse(user, accessToken));
}
