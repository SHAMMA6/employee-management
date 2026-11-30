import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';

/** The API's Identity password policy (PLAN §8 S1), mirrored for live feedback. The server remains the authority. */
export interface PasswordRule {
  key: string;
  label: string;
  test: (value: string) => boolean;
}

export const PASSWORD_RULES: readonly PasswordRule[] = [
  { key: 'minLength', label: 'At least 8 characters', test: (v) => v.length >= 8 },
  { key: 'upper', label: 'An upper-case letter', test: (v) => /[A-Z]/.test(v) },
  { key: 'lower', label: 'A lower-case letter', test: (v) => /[a-z]/.test(v) },
  { key: 'digit', label: 'A digit', test: (v) => /\d/.test(v) },
  { key: 'symbol', label: 'A symbol (e.g. ! # $ %)', test: (v) => /[^A-Za-z0-9]/.test(v) },
];

/** Fails with `{ passwordPolicy: string[] }` listing the unmet rule keys. Empty values are left to `required`. */
export const passwordPolicyValidator: ValidatorFn = (control: AbstractControl): ValidationErrors | null => {
  const value = typeof control.value === 'string' ? control.value : '';
  if (!value) {
    return null;
  }
  const failed = PASSWORD_RULES.filter((rule) => !rule.test(value)).map((rule) => rule.key);
  return failed.length ? { passwordPolicy: failed } : null;
};

/** Group validator: `confirmKey` must equal `passwordKey` (error set on the confirm control as `mismatch`). */
export function matchingPasswordsValidator(passwordKey: string, confirmKey: string): ValidatorFn {
  return (group: AbstractControl): ValidationErrors | null => {
    const password = group.get(passwordKey)?.value;
    const confirm = group.get(confirmKey);
    if (!confirm) {
      return null;
    }
    const mismatch = !!confirm.value && password !== confirm.value;
    const others = { ...(confirm.errors ?? {}) };
    delete others['mismatch'];
    confirm.setErrors(mismatch ? { ...others, mismatch: true } : Object.keys(others).length ? others : null);
    return mismatch ? { mismatch: true } : null;
  };
}
