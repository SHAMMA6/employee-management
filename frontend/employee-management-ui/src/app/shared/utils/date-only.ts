import { DateOnlyString } from '../../core/models/api.models';

// Date-only values ('yyyy-MM-dd') are built from the local date parts. Never use toISOString() for them: it converts
// to UTC first, which moves the day for anyone east or west of Greenwich (PLAN §9.3).

const DATE_ONLY = /^(\d{4})-(\d{2})-(\d{2})$/;

/** Formats a Date's local calendar day as 'yyyy-MM-dd'. */
export function toDateOnly(date: Date): DateOnlyString {
  const pad = (value: number) => String(value).padStart(2, '0');
  return `${String(date.getFullYear()).padStart(4, '0')}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}

/** Parses 'yyyy-MM-dd' into a local-midnight Date; null when the text is not a real calendar date. */
export function parseDateOnly(value: string | null | undefined): Date | null {
  const match = DATE_ONLY.exec(value ?? '');
  if (!match) {
    return null;
  }
  const [year, month, day] = [Number(match[1]), Number(match[2]), Number(match[3])];
  const date = new Date(year, month - 1, day);
  date.setFullYear(year); // years 0–99 would otherwise map to 1900–1999
  return date.getFullYear() === year && date.getMonth() === month - 1 && date.getDate() === day ? date : null;
}

/** Same calendar day `years` years later (negative = earlier); Feb 29 becomes Feb 28 in a common year. */
export function addYears(date: Date, years: number): Date {
  const result = new Date(date.getFullYear() + years, date.getMonth(), 1);
  const lastDay = new Date(result.getFullYear(), result.getMonth() + 1, 0).getDate();
  result.setDate(Math.min(date.getDate(), lastDay));
  return result;
}

/** Adds whole days to a 'yyyy-MM-dd' value. */
export function addDays(value: DateOnlyString, days: number): DateOnlyString {
  const date = parseDateOnly(value);
  if (!date) {
    throw new Error(`Invalid date-only value: ${value}`);
  }
  date.setDate(date.getDate() + days);
  return toDateOnly(date);
}

/**
 * Whole years between a date of birth and `today` (both date-only), matching the API's AgeCalculator: the age goes up
 * on the birthday; a 29 February birthday counts from 1 March in common years.
 */
export function calculateAge(dateOfBirth: Date, today: Date): number {
  let age = today.getFullYear() - dateOfBirth.getFullYear();
  const beforeBirthday =
    today.getMonth() < dateOfBirth.getMonth() ||
    (today.getMonth() === dateOfBirth.getMonth() && today.getDate() < dateOfBirth.getDate());
  if (beforeBirthday) {
    age--;
  }
  return age;
}
