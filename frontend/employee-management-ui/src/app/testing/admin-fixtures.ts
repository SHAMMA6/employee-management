import { signal } from '@angular/core';

import { AttendanceRecord, EmployeeDetails, EmployeeListItem, PagedResult } from '../core/models/api.models';
import { BreakpointService } from '../core/services/breakpoint.service';

export function employeeItem(overrides: Partial<EmployeeListItem> = {}): EmployeeListItem {
  return {
    id: 'e1',
    employeeNumber: 'EMP-00002',
    firstName: 'Layla',
    lastName: 'Haddad',
    fullName: 'Layla Haddad',
    email: 'layla@example.com',
    phoneNumber: '+971501234567',
    maskedNationalId: '••••••••4567',
    age: 31,
    role: 'Employee',
    isActive: true,
    hasSignature: false,
    createdAtUtc: '2026-11-01T08:00:00Z',
    ...overrides,
  };
}

export function employeeDetails(overrides: Partial<EmployeeDetails> = {}): EmployeeDetails {
  return {
    ...employeeItem(),
    userName: 'EMP-00002',
    nationalId: '784199512344567',
    dateOfBirth: '1995-03-14',
    updatedAtUtc: null,
    rowVersion: 'AAAAAAAAB9E=',
    ...overrides,
  };
}

export function attendanceRecord(overrides: Partial<AttendanceRecord> = {}): AttendanceRecord {
  return {
    id: 'a1',
    employeeId: 'e1',
    employeeNumber: 'EMP-00002',
    employeeName: 'Layla Haddad',
    attendanceDate: '2026-11-29',
    checkInAtUtc: '2026-11-29T04:02:00Z',
    checkInLocal: '08:02',
    checkOutAtUtc: '2026-11-29T13:04:00Z',
    checkOutLocal: '17:04',
    workedMinutes: 542,
    status: 'Present',
    isCheckOutMissing: false,
    isCorrected: false,
    rowVersion: 'AAAAAAAAB9E=',
    ...overrides,
  };
}

export function paged<T>(items: T[], overrides: Partial<PagedResult<T>> = {}): PagedResult<T> {
  return { items, page: 1, pageSize: 10, totalCount: items.length, totalPages: 1, ...overrides };
}

/** A BreakpointService whose handset flag the test controls. */
export function fakeBreakpoints(handset = false) {
  const isHandset = signal(handset);
  const service = {
    isHandset,
    isCompact: signal(handset),
    isDesktop: signal(!handset),
  } as unknown as BreakpointService;
  return { service, isHandset };
}
