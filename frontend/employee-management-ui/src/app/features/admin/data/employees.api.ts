import { HttpClient, HttpContext } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';

import { inlineErrors } from '../../../core/http/http-context.tokens';
import {
  CreateEmployeeRequest,
  CreateEmployeeResponse,
  EmployeeDetails,
  EmployeeListItem,
  PagedResult,
  PageQuery,
  ResetPasswordResponse,
  Role,
  SignatureInfo,
  UpdateEmployeeRequest,
} from '../../../core/models/api.models';
import { toHttpParams } from '../../../shared/utils/http-params';

export type EmployeeStatusFilter = 'active' | 'inactive';

/** GET /api/employees filters (PLAN §6.1, D-33). */
export interface EmployeeListQuery extends PageQuery {
  status?: EmployeeStatusFilter | null;
  role?: Role | null;
}

/** Sort keys the API accepts for the employee list (whitelist, D-33). */
export const EMPLOYEE_SORT_FIELDS = ['employeeNumber', 'lastName', 'email', 'phoneNumber', 'isActive'] as const;
export type EmployeeSortField = (typeof EMPLOYEE_SORT_FIELDS)[number];

/** Admin employee endpoints (PLAN §6.2). Form submissions show their errors inline; actions toast on failure. */
@Injectable({ providedIn: 'root' })
export class EmployeesApi {
  private readonly http = inject(HttpClient);
  private readonly base = '/api/employees';

  list(query: EmployeeListQuery, context?: HttpContext): Observable<PagedResult<EmployeeListItem>> {
    return this.http.get<PagedResult<EmployeeListItem>>(this.base, { params: toHttpParams(query), context });
  }

  get(id: string, context?: HttpContext): Observable<EmployeeDetails> {
    return this.http.get<EmployeeDetails>(`${this.base}/${encodeURIComponent(id)}`, { context });
  }

  create(request: CreateEmployeeRequest): Observable<CreateEmployeeResponse> {
    return this.http.post<CreateEmployeeResponse>(this.base, request, { context: inlineErrors() });
  }

  update(id: string, request: UpdateEmployeeRequest): Observable<EmployeeDetails> {
    return this.http.put<EmployeeDetails>(`${this.base}/${encodeURIComponent(id)}`, request, {
      context: inlineErrors(),
    });
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(`${this.base}/${encodeURIComponent(id)}`);
  }

  setStatus(id: string, isActive: boolean): Observable<EmployeeDetails> {
    return this.http.patch<EmployeeDetails>(`${this.base}/${encodeURIComponent(id)}/status`, { isActive });
  }

  resetPassword(id: string): Observable<ResetPasswordResponse> {
    return this.http.post<ResetPasswordResponse>(`${this.base}/${encodeURIComponent(id)}/reset-password`, null);
  }

  /** URL of the signature image (fetched with auth by app-secure-image). */
  signatureUrl(id: string): string {
    return `${this.base}/${encodeURIComponent(id)}/signature`;
  }

  uploadSignature(id: string, file: File): Observable<SignatureInfo> {
    const body = new FormData();
    body.append('file', file, file.name);
    return this.http.post<SignatureInfo>(this.signatureUrl(id), body, { context: inlineErrors() });
  }

  removeSignature(id: string): Observable<void> {
    return this.http.delete<void>(this.signatureUrl(id));
  }
}
