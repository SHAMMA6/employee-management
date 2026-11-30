import { AttendanceRecord, TodayAttendance, WeeklySummary } from '../core/models/api.models';

export function todayAttendance(overrides: Partial<TodayAttendance> = {}): TodayAttendance {
  return {
    businessDate: '2026-11-30',
    serverTimeUtc: '2026-11-30T04:00:00Z',
    serverTimeLocal: '2026-11-30T08:00:00',
    timeZoneId: 'Asia/Dubai',
    checkInWindowStart: '07:30',
    checkInWindowEnd: '09:00',
    lateAfter: '08:30',
    windowState: 'Open',
    record: null,
    isDemoClock: true,
    ...overrides,
  };
}

export function myRecord(overrides: Partial<AttendanceRecord> = {}): AttendanceRecord {
  return {
    id: 'r1',
    employeeId: 'e1',
    employeeNumber: 'EMP-00002',
    employeeName: 'Layla Haddad',
    attendanceDate: '2026-11-30',
    checkInAtUtc: '2026-11-30T04:00:00Z',
    checkInLocal: '08:00',
    checkOutAtUtc: null,
    checkOutLocal: null,
    workedMinutes: null,
    status: 'Present',
    isCheckOutMissing: false,
    isCorrected: false,
    rowVersion: 'AAAAAAAAB9E=',
    ...overrides,
  };
}

export function weeklySummary(weekStart = '2026-11-30', overrides: Partial<WeeklySummary> = {}): WeeklySummary {
  const days = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday'] as const;
  const [y, m, d] = weekStart.split('-').map(Number);
  const pad = (value: number) => String(value).padStart(2, '0');
  return {
    weekStart,
    weekEnd: (() => {
      const end = new Date(y, m - 1, d + 6);
      return `${end.getFullYear()}-${pad(end.getMonth() + 1)}-${pad(end.getDate())}`;
    })(),
    totalWorkedMinutes: 540,
    targetMinutes: 2400,
    daysPresent: 1,
    lateCount: 0,
    missingCheckOutCount: 0,
    days: days.map((dayOfWeek, index) => {
      const date = new Date(y, m - 1, d + index);
      return {
        date: `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`,
        dayOfWeek,
        status: index === 0 ? 'Present' : index < 5 ? 'Upcoming' : 'Off',
        checkInLocal: index === 0 ? '08:00' : null,
        checkOutLocal: index === 0 ? '17:00' : null,
        workedMinutes: index === 0 ? 540 : null,
        isCheckOutMissing: false,
      };
    }),
    ...overrides,
  };
}
