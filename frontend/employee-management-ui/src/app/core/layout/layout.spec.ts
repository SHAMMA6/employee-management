import { ADMIN_USER, EMPLOYEE_USER } from '../../testing/auth-fixtures';
import { currentServerLocalTime, DemoClockState } from '../services/demo-clock.service';
import { navSectionsFor } from './nav-items';

describe('navSectionsFor', () => {
  it('AdminWithProfile_GetsAdministrationAndMyWorkspace', () => {
    const sections = navSectionsFor(ADMIN_USER);
    expect(sections.map((s) => s.title)).toEqual(['Administration', 'My workspace']);
    expect(sections[0].items.map((i) => i.link)).toEqual([
      '/admin/dashboard',
      '/admin/employees',
      '/admin/attendance',
      '/admin/audit-logs',
    ]);
  });

  it('AdminWithoutProfile_GetsOnlyAdministration', () => {
    expect(navSectionsFor({ ...ADMIN_USER, employeeId: null }).map((s) => s.title)).toEqual(['Administration']);
  });

  it('Employee_GetsOnlyTheirWorkspace', () => {
    const sections = navSectionsFor(EMPLOYEE_USER);
    expect(sections.length).toBe(1);
    expect(sections[0].items.every((i) => i.link.startsWith('/me/'))).toBeTrue();
  });

  it('SignedOut_GetsNothing', () => {
    expect(navSectionsFor(null)).toEqual([]);
  });
});

describe('currentServerLocalTime', () => {
  const state: DemoClockState = {
    isActive: true,
    localTime: '2026-11-30T08:00:00',
    timeZoneId: 'Asia/Dubai',
    receivedAtMs: 1_000_000,
  };

  it('AdvancesFromTheLastReadingByTheElapsedTime', () => {
    expect(currentServerLocalTime(state, 1_000_000)).toEqual({ date: '2026-11-30', time: '08:00' });
    expect(currentServerLocalTime(state, 1_000_000 + 15 * 60_000)).toEqual({ date: '2026-11-30', time: '08:15' });
  });

  it('RollsOverMidnight', () => {
    const late = { ...state, localTime: '2026-12-31T23:59:30' };
    expect(currentServerLocalTime(late, 1_000_000 + 60_000)).toEqual({ date: '2027-01-01', time: '00:00' });
  });
});
