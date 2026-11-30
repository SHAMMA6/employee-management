import { HttpClient, HttpContext } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';

import {
  AuditAction,
  AuditLogItem,
  DashboardSummary,
  DateOnlyString,
  PagedResult,
} from '../../../core/models/api.models';
import { toHttpParams } from '../../../shared/utils/http-params';

/** Entities the audit trail records (spec §6: employee and attendance changes). */
export const AUDIT_ENTITIES = ['Employee', 'AttendanceRecord'] as const;

export const AUDIT_ACTIONS: readonly AuditAction[] = [
  'Created',
  'Updated',
  'Deleted',
  'Activated',
  'Deactivated',
  'RoleChanged',
  'PasswordReset',
  'SignatureChanged',
  'SignatureRemoved',
  'AttendanceCorrected',
];

export interface AuditLogQuery {
  from?: DateOnlyString | null;
  to?: DateOnlyString | null;
  entityName?: string | null;
  action?: AuditAction | null;
  /** Entity ID or user name. */
  search?: string | null;
  page?: number;
  pageSize?: number;
}

/** Dashboard and audit log endpoints (PLAN §6.2). */
@Injectable({ providedIn: 'root' })
export class AdminReportsApi {
  private readonly http = inject(HttpClient);

  dashboard(context?: HttpContext): Observable<DashboardSummary> {
    return this.http.get<DashboardSummary>('/api/dashboard/summary', { context });
  }

  auditLogs(query: AuditLogQuery, context?: HttpContext): Observable<PagedResult<AuditLogItem>> {
    return this.http.get<PagedResult<AuditLogItem>>('/api/audit-logs', { params: toHttpParams(query), context });
  }
}
