import { myRecord, todayAttendance } from '../../../testing/employee-fixtures';
import {
  checkInCardView,
  formatClock,
  greetingFor,
  liveServerTime,
  toSeconds,
  windowCountdown,
  windowStateAt,
  workedMinutesNow,
} from './check-in-card';

describe('check-in card view logic', () => {
  describe('liveServerTime', () => {
    const snapshot = {
      serverTimeUtc: '2026-11-30T19:59:30Z',
      serverTimeLocal: '2026-11-30T23:59:30',
      receivedAtMs: 1000,
    };

    it('AddsOnlyTheElapsedTimeToTheServerReading', () => {
      const live = liveServerTime(snapshot, 1000 + 15_000);
      expect(live.time).toBe('23:59:45');
      expect(live.date).toBe('2026-11-30');
      expect(live.utcMs).toBe(Date.parse('2026-11-30T19:59:45Z'));
    });

    it('RollsOverToTheNextBusinessDayAtMidnight', () => {
      const live = liveServerTime(snapshot, 1000 + 31_000);
      expect(live.date).toBe('2026-12-01');
      expect(live.time).toBe('00:00:01');
      expect(live.secondsOfDay).toBe(1);
    });

    it('NeverRunsBackwardsWhenTheBrowserClockJumps', () => {
      expect(liveServerTime(snapshot, 0).time).toBe('23:59:30');
    });
  });

  describe('windowStateAt (D-02: 09:00:00 inclusive)', () => {
    const at = (time: string) => windowStateAt(toSeconds(time), '07:30', '09:00');

    it('Boundaries', () => {
      expect(at('07:29:59')).toBe('NotOpenYet');
      expect(at('07:30:00')).toBe('Open');
      expect(at('08:30:01')).toBe('Open');
      expect(at('09:00:00')).toBe('Open');
      expect(at('09:00:01')).toBe('Closed');
      expect(at('09:15:00')).toBe('Closed');
    });
  });

  describe('windowCountdown', () => {
    it('CountsDownToOpeningAndClosing', () => {
      expect(windowCountdown(toSeconds('07:05:00'), 'NotOpenYet', '07:30', '09:00')).toBe('Opens in 25 min');
      expect(windowCountdown(toSeconds('08:48:00'), 'Open', '07:30', '09:00')).toBe('Closes in 13 min');
      expect(windowCountdown(toSeconds('09:00:00'), 'Open', '07:30', '09:00')).toBe('Closes in 1 s');
      expect(windowCountdown(toSeconds('05:00:00'), 'NotOpenYet', '07:30', '09:00')).toBe('Opens in 2 h 30 min');
      expect(windowCountdown(toSeconds('10:00:00'), 'Closed', '07:30', '09:00')).toBeNull();
    });
  });

  describe('checkInCardView (D-29)', () => {
    it('NotCheckedIn_WindowOpen_CheckInIsThePrimaryAction', () => {
      const view = checkInCardView(todayAttendance());
      expect(view.phase).toBe('not-checked-in');
      expect(view.checkInEmphasized).toBeTrue();
      expect(view.showCheckOut).toBeFalse();
      expect(view.windowLabel).toBe('Open until 9:00 AM');
      expect(view.windowTone).toBe('success');
      expect(view.hint).toBe('Check-ins after 8:30 AM are marked late.');
    });

    it('NotCheckedIn_WindowClosed_CheckInStaysVisibleButDeEmphasized', () => {
      const view = checkInCardView(todayAttendance({ windowState: 'Closed' }));
      expect(view.checkInEmphasized).toBeFalse();
      expect(view.windowLabel).toBe('Closed');
      expect(view.windowTone).toBe('danger');
      expect(view.hint).toBe('Check-in is available between 7:30 AM and 9:00 AM.');
    });

    it('NotOpenYet_ShowsWhenItOpens', () => {
      const view = checkInCardView(todayAttendance({ windowState: 'NotOpenYet' }));
      expect(view.windowLabel).toBe('Opens at 7:30 AM');
      expect(view.checkInEmphasized).toBeFalse();
    });

    it('CheckedIn_OffersCheckOutAndKeepsCheckInDeEmphasized', () => {
      const view = checkInCardView(todayAttendance({ record: myRecord({ status: 'Late' }) }));
      expect(view.phase).toBe('checked-in');
      expect(view.showCheckOut).toBeTrue();
      expect(view.checkInEmphasized).toBeFalse();
      expect(view.status).toBe('Late');
    });

    it('CheckedOut_HasNoCheckOutAction', () => {
      const view = checkInCardView(
        todayAttendance({
          record: myRecord({ checkOutLocal: '17:04', checkOutAtUtc: '2026-11-30T13:04:00Z', workedMinutes: 544 }),
        }),
      );
      expect(view.phase).toBe('checked-out');
      expect(view.showCheckOut).toBeFalse();
      expect(view.hint).toBeNull();
    });

    it('LiveWindowStateOverridesTheStaleServerState', () => {
      const view = checkInCardView(todayAttendance({ windowState: 'Open' }), 'Closed');
      expect(view.windowState).toBe('Closed');
      expect(view.checkInEmphasized).toBeFalse();
    });
  });

  it('FormatClock_UsesTheSpecMessageFormat', () => {
    expect(formatClock('07:30')).toBe('7:30 AM');
    expect(formatClock('09:00')).toBe('9:00 AM');
    expect(formatClock('12:05')).toBe('12:05 PM');
    expect(formatClock('00:15')).toBe('12:15 AM');
    expect(formatClock('17:04:59')).toBe('5:04 PM');
    expect(formatClock(null)).toBe('');
  });

  it('WorkedMinutesNow_IsLiveUntilCheckOut', () => {
    const record = myRecord();
    expect(workedMinutesNow(null, 0)).toBeNull();
    expect(workedMinutesNow(record, Date.parse('2026-11-30T06:30:59Z'))).toBe(150);
    expect(workedMinutesNow(myRecord({ workedMinutes: 544 }), Date.parse('2026-11-30T20:00:00Z'))).toBe(544);
  });

  it('Greeting_FollowsTheBusinessHour', () => {
    expect(greetingFor(toSeconds('08:00'))).toBe('Good morning');
    expect(greetingFor(toSeconds('13:00'))).toBe('Good afternoon');
    expect(greetingFor(toSeconds('19:00'))).toBe('Good evening');
  });
});
