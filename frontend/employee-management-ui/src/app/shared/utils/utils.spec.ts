import { HttpErrorResponse, HttpHeaders, HttpResponse } from '@angular/common/http';
import { FormControl, FormGroup, Validators } from '@angular/forms';

import { problem } from '../../testing/auth-fixtures';
import { applyServerErrors } from './apply-server-errors';
import { addDays, addYears, parseDateOnly, toDateOnly } from './date-only';
import { fileNameFromContentDisposition, saveResponseAsFile } from './file-download';
import { matchingPasswordsValidator, passwordPolicyValidator } from './password-policy';

describe('date-only', () => {
  it('ToDateOnly_UsesTheLocalCalendarDay_NotUtc', () => {
    // Late evening local time: toISOString() would roll over to the next day for anyone west of UTC (and an early
    // morning date rolls back for anyone east of it). The date parts never move.
    const lateEvening = new Date(1995, 4, 17, 23, 30);
    const earlyMorning = new Date(1995, 4, 17, 0, 15);
    expect(toDateOnly(lateEvening)).toBe('1995-05-17');
    expect(toDateOnly(earlyMorning)).toBe('1995-05-17');
  });

  it('ToDateOnly_PadsMonthAndDay', () => {
    expect(toDateOnly(new Date(2026, 0, 5))).toBe('2026-01-05');
  });

  it('ParseDateOnly_RoundTripsAndRejectsImpossibleDates', () => {
    expect(toDateOnly(parseDateOnly('2024-02-29')!)).toBe('2024-02-29');
    expect(parseDateOnly('2023-02-29')).toBeNull();
    expect(parseDateOnly('2026-13-01')).toBeNull();
    expect(parseDateOnly('2026-1-1')).toBeNull();
    expect(parseDateOnly(null)).toBeNull();
  });

  it('AddYears_ClampsFeb29', () => {
    expect(toDateOnly(addYears(new Date(2024, 1, 29), -18))).toBe('2006-02-28');
    expect(toDateOnly(addYears(new Date(2026, 10, 30), -18))).toBe('2008-11-30');
  });

  it('AddDays_CrossesMonthAndYear', () => {
    expect(addDays('2026-12-31', 1)).toBe('2027-01-01');
    expect(addDays('2026-03-01', -1)).toBe('2026-02-28');
  });
});

describe('applyServerErrors', () => {
  function employeeForm() {
    return new FormGroup({
      firstName: new FormControl('Layla', Validators.required),
      nationalId: new FormControl('784-1990-1234567-1'),
      email: new FormControl('layla@example.com'),
    });
  }

  it('FieldErrors_AreSetOnTheMatchingControls', () => {
    const form = employeeForm();
    const error = new HttpErrorResponse({
      status: 409,
      error: problem(409, 'employee.national_id_taken', 'An employee with this National ID already exists.', {
        nationalId: ['An employee with this National ID already exists.'],
      }),
    });

    const unmatched = applyServerErrors(form, error);

    expect(unmatched).toEqual([]);
    expect(form.controls.nationalId.getError('server')).toBe('An employee with this National ID already exists.');
    expect(form.controls.nationalId.touched).toBeTrue();
    expect(form.controls.email.errors).toBeNull();
  });

  it('PascalCaseKeys_StillMatch', () => {
    const form = employeeForm();
    applyServerErrors(form, { errors: { Email: ['This email is already in use.'] } });
    expect(form.controls.email.getError('server')).toBe('This email is already in use.');
  });

  it('UnknownKeys_AreReturnedForAFormLevelMessage', () => {
    const form = employeeForm();
    const unmatched = applyServerErrors(form, { errors: { rowVersion: ['Stale.'], '': ['General.'] } });
    expect(unmatched).toEqual(['Stale.', 'General.']);
  });

  it('EditingTheField_ClearsTheServerError', () => {
    const form = employeeForm();
    applyServerErrors(form, { errors: { firstName: ['Too short.'] } });
    expect(form.controls.firstName.hasError('server')).toBeTrue();

    form.controls.firstName.setValue('Laylaa');
    expect(form.controls.firstName.hasError('server')).toBeFalse();
  });

  it('ExistingValidatorErrors_AreKept', () => {
    const form = employeeForm();
    form.controls.firstName.setValue('');
    applyServerErrors(form, { errors: { firstName: ['Server says no.'] } });
    expect(form.controls.firstName.hasError('required')).toBeTrue();
    expect(form.controls.firstName.hasError('server')).toBeTrue();
  });

  it('NoProblemBody_DoesNothing', () => {
    const form = employeeForm();
    expect(applyServerErrors(form, new HttpErrorResponse({ status: 500 }))).toEqual([]);
    expect(form.valid).toBeTrue();
  });
});

describe('file download', () => {
  it('FileName_FromQuotedOrPlainFilename', () => {
    expect(fileNameFromContentDisposition('attachment; filename="attendance_20261101_20261130.csv"')).toBe(
      'attendance_20261101_20261130.csv',
    );
    expect(fileNameFromContentDisposition('attachment; filename=report.xlsx')).toBe('report.xlsx');
  });

  it('FileName_PrefersRfc5987FilenameStar', () => {
    expect(
      fileNameFromContentDisposition(
        "attachment; filename=attendance.csv; filename*=UTF-8''attendance_%D8%B9%D8%B1%D8%A8%D9%8A.csv",
      ),
    ).toBe('attendance_عربي.csv');
  });

  it('FileName_NeverContainsAPath', () => {
    expect(fileNameFromContentDisposition('attachment; filename="../../etc/passwd"')).toBe('.._.._etc_passwd');
  });

  it('FileName_MissingHeader_ReturnsNull', () => {
    expect(fileNameFromContentDisposition(null)).toBeNull();
    expect(fileNameFromContentDisposition('inline')).toBeNull();
  });

  it('SaveResponseAsFile_ClicksADownloadLinkWithTheServerName', () => {
    const anchor = document.createElement('a');
    const click = spyOn(anchor, 'click');
    spyOn(document, 'createElement').and.returnValue(anchor);
    spyOn(URL, 'createObjectURL').and.returnValue('blob:test');
    const response = new HttpResponse({
      body: new Blob(['a,b']),
      headers: new HttpHeaders({ 'Content-Disposition': 'attachment; filename="export.csv"' }),
    });

    const name = saveResponseAsFile(response, 'fallback.csv');

    expect(name).toBe('export.csv');
    expect(anchor.download).toBe('export.csv');
    expect(click).toHaveBeenCalled();
  });
});

describe('password policy', () => {
  it('WeakPasswords_ListTheMissingRules', () => {
    expect(passwordPolicyValidator(new FormControl('short'))).toEqual({
      passwordPolicy: ['minLength', 'upper', 'digit', 'symbol'],
    });
    expect(passwordPolicyValidator(new FormControl('Str0ng#Pass'))).toBeNull();
    expect(passwordPolicyValidator(new FormControl(''))).toBeNull();
  });

  it('Mismatch_IsFlaggedOnTheConfirmField', () => {
    const form = new FormGroup(
      { password: new FormControl('Str0ng#Pass'), confirm: new FormControl('Str0ng#Pas') },
      { validators: matchingPasswordsValidator('password', 'confirm') },
    );
    expect(form.controls.confirm.hasError('mismatch')).toBeTrue();

    form.controls.confirm.setValue('Str0ng#Pass');
    expect(form.controls.confirm.hasError('mismatch')).toBeFalse();
    expect(form.valid).toBeTrue();
  });
});
