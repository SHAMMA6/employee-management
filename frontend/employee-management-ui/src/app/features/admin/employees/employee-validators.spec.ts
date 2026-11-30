import { FormControl } from '@angular/forms';

import {
  dateOfBirthBounds,
  dateOfBirthValidator,
  nationalIdValidator,
  normalizeNationalId,
  personNameValidator,
  phoneNumberValidator,
} from './employee-validators';

describe('employee validators (mirror of PLAN §7.1)', () => {
  const check = (validator: typeof personNameValidator, value: unknown) => validator(new FormControl(value));

  describe('personNameValidator', () => {
    it('LatinArabicAndPunctuatedNames_AreValid', () => {
      for (const name of ['Layla', 'ليلى', "O'Brien", 'Jean-Luc', 'Abd al-Rahman', 'St. John', 'Zoë']) {
        expect(check(personNameValidator, name)).withContext(name).toBeNull();
      }
    });

    it('TooShortOrTooLong_FailsLength', () => {
      expect(check(personNameValidator, 'A')).toEqual({ nameLength: true });
      expect(check(personNameValidator, 'A'.repeat(51))).toEqual({ nameLength: true });
      expect(check(personNameValidator, '  Al  ')).toBeNull(); // trimmed to 2 characters
    });

    it('DigitsSymbolsOrLeadingPunctuation_FailPattern', () => {
      for (const name of ['Layla2', 'Omar!', '-Omar', "'Ali", 'Sara<script>']) {
        expect(check(personNameValidator, name)).withContext(name).toEqual({ namePattern: true });
      }
    });

    it('Empty_IsLeftToRequired', () => {
      expect(check(personNameValidator, '')).toBeNull();
    });
  });

  describe('nationalIdValidator', () => {
    it('Normalize_RemovesSpacesAndHyphensAndUpperCases', () => {
      expect(normalizeNationalId(' 784-1990 1234567-1 ')).toBe('784199012345671');
      expect(normalizeNationalId('ab-12 cd')).toBe('AB12CD');
    });

    it('HyphenatedAndSpacedIds_AreValidAfterNormalization', () => {
      expect(check(nationalIdValidator, '784-1990-1234567-1')).toBeNull();
      expect(check(nationalIdValidator, 'ab 123')).toBeNull();
    });

    it('TooShortTooLongOrSymbols_AreInvalid', () => {
      expect(check(nationalIdValidator, '1234')).toEqual({ nationalId: true });
      expect(check(nationalIdValidator, '1'.repeat(21))).toEqual({ nationalId: true });
      expect(check(nationalIdValidator, '12345#')).toEqual({ nationalId: true });
    });
  });

  describe('phoneNumberValidator', () => {
    it('LocalAndInternationalFormats_AreAccepted', () => {
      for (const phone of ['050 123 4567', '+971 50 123 4567', '(04) 123-4567', '+971501234567']) {
        expect(check(phoneNumberValidator, phone)).withContext(phone).toBeNull();
      }
    });

    it('LettersOrWrongDigitCount_AreRejected', () => {
      for (const phone of ['call me', '12345', '+1234567890123456', '050-ABC-4567']) {
        expect(check(phoneNumberValidator, phone)).withContext(phone).toEqual({ phone: true });
      }
    });
  });

  describe('dateOfBirthValidator', () => {
    const today = new Date(2026, 10, 30); // 30 Nov 2026
    const validator = dateOfBirthValidator(() => today);
    const dob = (year: number, month: number, day: number) =>
      validator(new FormControl(new Date(year, month - 1, day)));

    it('Exactly18Today_IsValid', () => {
      expect(dob(2008, 11, 30)).toBeNull();
    });

    it('OneDayShortOf18_IsRejected', () => {
      expect(dob(2008, 12, 1)).toEqual({ ageRange: { min: 18, max: 100, actual: 17 } });
    });

    it('Age100_IsValid_And101_IsRejected', () => {
      expect(dob(1926, 11, 30)).toBeNull();
      expect(dob(1925, 11, 30)).toEqual({ ageRange: { min: 18, max: 100, actual: 101 } });
    });

    it('FutureDate_IsRejected', () => {
      expect(dob(2026, 12, 1)).toEqual({ dateInFuture: true });
    });

    it('Bounds_MatchTheAgeRule', () => {
      const { min, max } = dateOfBirthBounds(today);
      expect(max).toEqual(new Date(2008, 10, 30));
      expect(min).toEqual(new Date(1925, 11, 1));
      expect(validator(new FormControl(min))).toBeNull();
      expect(validator(new FormControl(max))).toBeNull();
    });
  });
});
