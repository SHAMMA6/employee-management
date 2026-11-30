import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';

import { addYears, calculateAge } from '../../../shared/utils/date-only';

// Client mirrors of the API's employee rules (PLAN §7.1). They give instant feedback only; the API re-validates
// everything and its messages are mapped back onto the fields (applyServerErrors).

export const NAME_MIN_LENGTH = 2;
export const NAME_MAX_LENGTH = 50;
export const MIN_AGE = 18;
export const MAX_AGE = 100;

/** Unicode letters (Arabic included) and marks, then letters, spaces, apostrophes, hyphens and dots (D-15). */
const NAME_PATTERN = /^[\p{L}\p{M}][\p{L}\p{M} '.-]*$/u;
/** National ID after normalization (D-13). */
const NATIONAL_ID_PATTERN = /^[A-Z0-9]{5,20}$/;
/** Phone characters the API's parser accepts; libphonenumber on the server decides validity (D-14). */
const PHONE_CHARACTERS = /^\+?[\d\s().-]+$/;

/** First/last name: 2–50 characters after trimming, letters and `' - .` only. */
export const personNameValidator: ValidatorFn = (control: AbstractControl): ValidationErrors | null => {
  const value = typeof control.value === 'string' ? control.value.trim() : '';
  if (!value) {
    return null;
  }
  if (value.length < NAME_MIN_LENGTH || value.length > NAME_MAX_LENGTH) {
    return { nameLength: true };
  }
  return NAME_PATTERN.test(value) ? null : { namePattern: true };
};

/** Normalizes a National ID the way the API does: trim, drop spaces and hyphens, upper-case. */
export function normalizeNationalId(value: string): string {
  return value.replace(/[\s-]/g, '').toUpperCase();
}

export const nationalIdValidator: ValidatorFn = (control: AbstractControl): ValidationErrors | null => {
  const value = typeof control.value === 'string' ? control.value : '';
  if (!value.trim()) {
    return null;
  }
  return NATIONAL_ID_PATTERN.test(normalizeNationalId(value)) ? null : { nationalId: true };
};

/** A plausible phone number: allowed characters and 7–15 digits (E.164 maximum). */
export const phoneNumberValidator: ValidatorFn = (control: AbstractControl): ValidationErrors | null => {
  const value = typeof control.value === 'string' ? control.value.trim() : '';
  if (!value) {
    return null;
  }
  const digits = value.replace(/\D/g, '').length;
  return PHONE_CHARACTERS.test(value) && digits >= 7 && digits <= 15 ? null : { phone: true };
};

/** Date of birth: not in the future and age 18–100 on `today()` (D-16). */
export function dateOfBirthValidator(today: () => Date = () => new Date()): ValidatorFn {
  return (control: AbstractControl): ValidationErrors | null => {
    const value: unknown = control.value;
    if (!(value instanceof Date)) {
      return null;
    }
    if (Number.isNaN(value.getTime())) {
      return { dateInvalid: true };
    }
    const now = startOfDay(today());
    if (value > now) {
      return { dateInFuture: true };
    }
    const age = calculateAge(value, now);
    return age < MIN_AGE || age > MAX_AGE ? { ageRange: { min: MIN_AGE, max: MAX_AGE, actual: age } } : null;
  };
}

/** Datepicker bounds matching the age rule: the latest DOB is today − 18 years, the earliest today − 101 years + 1 day. */
export function dateOfBirthBounds(today: Date = new Date()): { min: Date; max: Date } {
  const now = startOfDay(today);
  const min = addYears(now, -(MAX_AGE + 1));
  min.setDate(min.getDate() + 1);
  return { min, max: addYears(now, -MIN_AGE) };
}

function startOfDay(date: Date): Date {
  return new Date(date.getFullYear(), date.getMonth(), date.getDate());
}
