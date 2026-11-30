import { AttendanceRecord, TodayAttendance, WindowState } from '../../../core/models/api.models';

// Pure view logic for the employee check-in card (PLAN §9.4, D-29). The server decides every rule; this file only
// turns its answer into what the card shows, and keeps the clock ticking between server reads.

/** A server reading plus the browser timestamp when it arrived. Only the elapsed time is used, never the browser's clock. */
export interface ServerClockSnapshot {
  serverTimeUtc: string;
  /** 'yyyy-MM-ddTHH:mm:ss' in the business time zone. */
  serverTimeLocal: string;
  receivedAtMs: number;
}

export interface LiveServerTime {
  /** 'yyyy-MM-dd' business date. */
  date: string;
  /** 'HH:mm:ss' business time. */
  time: string;
  /** Seconds since business midnight. */
  secondsOfDay: number;
  /** Current server UTC instant in ms. */
  utcMs: number;
}

const LOCAL_PATTERN = /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2}):(\d{2})/;

/** The server's business-local time now = the last server reading + the time elapsed since it arrived. */
export function liveServerTime(snapshot: ServerClockSnapshot, nowMs: number): LiveServerTime {
  const elapsed = Math.max(0, nowMs - snapshot.receivedAtMs);
  const utcMs = Date.parse(snapshot.serverTimeUtc) + elapsed;
  const match = LOCAL_PATTERN.exec(snapshot.serverTimeLocal);
  if (!match) {
    return { date: '', time: '', secondsOfDay: 0, utcMs };
  }
  const [, y, mo, d, h, mi, s] = match.map(Number);
  // Do the arithmetic on a UTC Date so the browser's own time zone and DST never interfere.
  const at = new Date(Date.UTC(y, mo - 1, d, h, mi, s) + elapsed);
  const pad = (value: number) => String(value).padStart(2, '0');
  return {
    date: `${at.getUTCFullYear()}-${pad(at.getUTCMonth() + 1)}-${pad(at.getUTCDate())}`,
    time: `${pad(at.getUTCHours())}:${pad(at.getUTCMinutes())}:${pad(at.getUTCSeconds())}`,
    secondsOfDay: at.getUTCHours() * 3600 + at.getUTCMinutes() * 60 + at.getUTCSeconds(),
    utcMs,
  };
}

/** 'HH:mm' or 'HH:mm:ss' → seconds since midnight. */
export function toSeconds(time: string): number {
  const [h, m, s] = time.split(':').map(Number);
  return h * 3600 + m * 60 + (s || 0);
}

/** '07:30' → '7:30 AM', '17:04' → '5:04 PM' (the format of the spec messages). */
export function formatClock(time: string | null | undefined): string {
  if (!time) {
    return '';
  }
  const [h, m] = time.split(':').map(Number);
  const suffix = h < 12 ? 'AM' : 'PM';
  const hour = h % 12 === 0 ? 12 : h % 12;
  return `${hour}:${String(m).padStart(2, '0')} ${suffix}`;
}

/**
 * Window state at a business time, matching D-02: open from the start second through the whole end second
 * (09:00:00 is allowed, 09:00:01 is not). Used to keep the chip correct between server reads.
 */
export function windowStateAt(secondsOfDay: number, start: string, end: string): WindowState {
  if (secondsOfDay < toSeconds(start)) {
    return 'NotOpenYet';
  }
  return secondsOfDay <= toSeconds(end) ? 'Open' : 'Closed';
}

/** "Opens in 25 min" / "Closes in 12 min" / null; under a minute shows seconds. */
export function windowCountdown(secondsOfDay: number, state: WindowState, start: string, end: string): string | null {
  const remaining =
    state === 'NotOpenYet'
      ? toSeconds(start) - secondsOfDay
      : state === 'Open'
        ? toSeconds(end) + 1 - secondsOfDay
        : null;
  if (remaining === null || remaining <= 0) {
    return null;
  }
  const verb = state === 'NotOpenYet' ? 'Opens' : 'Closes';
  if (remaining < 60) {
    return `${verb} in ${remaining} s`;
  }
  const minutes = Math.ceil(remaining / 60);
  if (minutes < 60) {
    return `${verb} in ${minutes} min`;
  }
  const hours = Math.floor(minutes / 60);
  const rest = minutes % 60;
  return `${verb} in ${hours} h${rest ? ` ${rest} min` : ''}`;
}

export type CardPhase = 'not-checked-in' | 'checked-in' | 'checked-out';
export type ChipTone = 'success' | 'neutral' | 'danger';

export interface CheckInCardView {
  phase: CardPhase;
  windowState: WindowState;
  windowLabel: string;
  windowTone: ChipTone;
  /**
   * D-29: the check-in button is always shown and always calls the API. It is the primary action only when it can
   * succeed (not checked in, window open); otherwise it is de-emphasized and the server's message explains why.
   */
  checkInEmphasized: boolean;
  /** Check-out is offered once checked in and not yet checked out (D-06: no window). */
  showCheckOut: boolean;
  /** 'Present' → On time, 'Late' → Late; null before check-in. */
  status: AttendanceRecord['status'] | null;
  hint: string | null;
}

/** Maps the server's TodayAttendance (and the live window state) to what the card shows. */
export function checkInCardView(today: TodayAttendance, windowState: WindowState = today.windowState): CheckInCardView {
  const record = today.record;
  const phase: CardPhase = !record ? 'not-checked-in' : record.checkOutLocal ? 'checked-out' : 'checked-in';
  const start = formatClock(today.checkInWindowStart);
  const end = formatClock(today.checkInWindowEnd);

  const windowLabel =
    windowState === 'Open' ? `Open until ${end}` : windowState === 'NotOpenYet' ? `Opens at ${start}` : 'Closed';
  const windowTone: ChipTone = windowState === 'Open' ? 'success' : windowState === 'Closed' ? 'danger' : 'neutral';

  let hint: string | null = null;
  if (phase === 'not-checked-in') {
    hint =
      windowState === 'Open'
        ? `Check-ins after ${formatClock(today.lateAfter)} are marked late.`
        : `Check-in is available between ${start} and ${end}.`;
  } else if (phase === 'checked-in') {
    hint = 'Remember to check out when you finish work.';
  }

  return {
    phase,
    windowState,
    windowLabel,
    windowTone,
    checkInEmphasized: phase === 'not-checked-in' && windowState === 'Open',
    showCheckOut: phase === 'checked-in',
    status: record?.status ?? null,
    hint,
  };
}

/** Minutes worked so far today: the server's value once checked out, otherwise live from the check-in instant. */
export function workedMinutesNow(record: AttendanceRecord | null, nowUtcMs: number): number | null {
  if (!record) {
    return null;
  }
  if (record.workedMinutes !== null) {
    return record.workedMinutes;
  }
  const started = Date.parse(record.checkInAtUtc);
  return Number.isNaN(started) ? null : Math.max(0, Math.floor((nowUtcMs - started) / 60000));
}

/** "Good morning" / "Good afternoon" / "Good evening" from the business hour. */
export function greetingFor(secondsOfDay: number): string {
  const hour = Math.floor(secondsOfDay / 3600);
  return hour < 12 ? 'Good morning' : hour < 17 ? 'Good afternoon' : 'Good evening';
}
