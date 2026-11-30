// API DTOs, mirrored from PLAN §6.3 (frozen contract) and the backend records.
// Conventions: IDs are GUID strings; date-only values are 'yyyy-MM-dd'; UTC timestamps are ISO-8601 with 'Z';
// local display times are 'HH:mm' strings computed by the server in the business time zone (PLAN D-27).

/** 'yyyy-MM-dd' */
export type DateOnlyString = string;
/** ISO-8601 UTC timestamp, e.g. '2026-11-30T04:02:00Z' */
export type UtcDateTimeString = string;

export type Role = 'Admin' | 'Employee';
export type SortDirection = 'asc' | 'desc';

// ---- Auth ------------------------------------------------------------------------------------------------------

export interface LoginRequest {
  userNameOrEmail: string;
  password: string;
}

export interface ChangePasswordRequest {
  currentPassword: string;
  newPassword: string;
}

export interface CurrentUser {
  userId: string;
  userName: string;
  email: string;
  displayName: string;
  roles: Role[];
  employeeId: string | null;
  mustChangePassword: boolean;
}

export interface AuthResponse {
  accessToken: string;
  accessTokenExpiresAtUtc: UtcDateTimeString;
  user: CurrentUser;
}

// ---- Paging ----------------------------------------------------------------------------------------------------

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface PageQuery {
  page?: number;
  pageSize?: number;
  sortBy?: string;
  sortDirection?: SortDirection;
  search?: string;
}

// ---- Employees -------------------------------------------------------------------------------------------------

export interface EmployeeListItem {
  id: string;
  employeeNumber: string;
  firstName: string;
  lastName: string;
  fullName: string;
  email: string;
  phoneNumber: string;
  maskedNationalId: string;
  age: number;
  role: Role;
  isActive: boolean;
  hasSignature: boolean;
  createdAtUtc: UtcDateTimeString;
}

export interface EmployeeDetails extends EmployeeListItem {
  userName: string;
  nationalId: string;
  dateOfBirth: DateOnlyString;
  updatedAtUtc: UtcDateTimeString | null;
  rowVersion: string;
}

export interface CreateEmployeeRequest {
  firstName: string;
  lastName: string;
  email: string;
  phoneNumber: string;
  nationalId: string;
  dateOfBirth: DateOnlyString;
  role: Role;
  isActive: boolean;
}

export interface UpdateEmployeeRequest {
  firstName: string;
  lastName: string;
  email: string;
  phoneNumber: string;
  nationalId: string;
  dateOfBirth: DateOnlyString;
  role: Role;
  rowVersion: string;
}

export interface CreateEmployeeResponse {
  employee: EmployeeDetails;
  temporaryPassword: string;
}

export interface ResetPasswordResponse {
  temporaryPassword: string;
}

export interface SignatureInfo {
  hasSignature: boolean;
  updatedAtUtc: UtcDateTimeString | null;
}

export interface MyProfile {
  employeeId: string;
  employeeNumber: string;
  firstName: string;
  lastName: string;
  fullName: string;
  email: string;
  phoneNumber: string;
  maskedNationalId: string;
  dateOfBirth: DateOnlyString;
  age: number;
  hasSignature: boolean;
  canUploadSignature: boolean;
}

// ---- Attendance ------------------------------------------------------------------------------------------------

export type AttendanceStatus = 'Present' | 'Late';
export type DayStatus = 'Present' | 'Late' | 'Absent' | 'Off' | 'Upcoming' | 'NotCheckedIn';
export type DailyBoardStatus = 'Present' | 'Late' | 'NotCheckedIn' | 'Absent' | 'Off';
export type WindowState = 'NotOpenYet' | 'Open' | 'Closed';
export type DayOfWeekName = 'Sunday' | 'Monday' | 'Tuesday' | 'Wednesday' | 'Thursday' | 'Friday' | 'Saturday';

export interface AttendanceRecord {
  id: string;
  employeeId: string;
  employeeNumber: string;
  employeeName: string;
  attendanceDate: DateOnlyString;
  checkInAtUtc: UtcDateTimeString;
  checkInLocal: string;
  checkOutAtUtc: UtcDateTimeString | null;
  checkOutLocal: string | null;
  workedMinutes: number | null;
  status: AttendanceStatus;
  isCheckOutMissing: boolean;
  isCorrected: boolean;
  rowVersion: string;
}

export interface AttendanceActionResponse {
  message: string;
  record: AttendanceRecord;
}

export interface TodayAttendance {
  businessDate: DateOnlyString;
  serverTimeUtc: UtcDateTimeString;
  /** 'yyyy-MM-ddTHH:mm:ss' in the business time zone */
  serverTimeLocal: string;
  timeZoneId: string;
  checkInWindowStart: string;
  checkInWindowEnd: string;
  lateAfter: string;
  windowState: WindowState;
  record: AttendanceRecord | null;
  isDemoClock: boolean;
}

export interface DaySummary {
  date: DateOnlyString;
  dayOfWeek: DayOfWeekName;
  status: DayStatus;
  checkInLocal: string | null;
  checkOutLocal: string | null;
  workedMinutes: number | null;
  isCheckOutMissing: boolean;
}

export interface WeeklySummary {
  weekStart: DateOnlyString;
  weekEnd: DateOnlyString;
  totalWorkedMinutes: number;
  targetMinutes: number;
  daysPresent: number;
  lateCount: number;
  missingCheckOutCount: number;
  days: DaySummary[];
}

export interface DailyAttendanceRow {
  employeeId: string;
  employeeNumber: string;
  fullName: string;
  status: DailyBoardStatus;
  attendanceId: string | null;
  checkInLocal: string | null;
  checkOutLocal: string | null;
  workedMinutes: number | null;
  isCheckOutMissing: boolean;
}

export interface EmployeeWeeklySummary {
  employeeId: string;
  employeeNumber: string;
  fullName: string;
  totalWorkedMinutes: number;
  daysPresent: number;
  lateCount: number;
  missingCheckOutCount: number;
}

export interface CorrectAttendanceRequest {
  checkInLocal: string;
  checkOutLocal: string | null;
  reason: string;
  rowVersion: string;
}

// ---- Dashboard & audit -----------------------------------------------------------------------------------------

export interface DashboardTrendPoint {
  weekStart: DateOnlyString;
  attendanceCount: number;
  lateCount: number;
  totalWorkedHours: number;
}

export interface DashboardSummary {
  businessDate: DateOnlyString;
  weekStart: DateOnlyString;
  totalActiveEmployees: number;
  checkedInToday: number;
  notCheckedInToday: number;
  lateArrivalsToday: number;
  attendanceRecordsThisWeek: number;
  averageWeeklyWorkedHours: number;
  missingCheckOutsLast7Days: number;
  trend: DashboardTrendPoint[];
}

export type AuditAction =
  | 'Created'
  | 'Updated'
  | 'Deleted'
  | 'Activated'
  | 'Deactivated'
  | 'RoleChanged'
  | 'PasswordReset'
  | 'SignatureChanged'
  | 'SignatureRemoved'
  | 'AttendanceCorrected';

export interface AuditChange {
  field: string;
  oldValue: string | null;
  newValue: string | null;
}

export interface AuditLogItem {
  id: number;
  userId: string | null;
  userName: string | null;
  action: AuditAction;
  entityName: string;
  entityId: string;
  changes: AuditChange[];
  ipAddress: string | null;
  createdAtUtc: UtcDateTimeString;
}

// ---- Demo clock (Development/Demo only, PLAN D-23 / D-32) ------------------------------------------------------

export interface SetDemoClockRequest {
  /** 'HH:mm' or 'HH:mm:ss' business-local time */
  time: string;
  date?: DateOnlyString;
}

export interface DemoClockResponse {
  /** 'yyyy-MM-ddTHH:mm:ss' business-local time */
  simulatedLocalTime: string;
  isActive: boolean;
  timeZoneId: string;
}
