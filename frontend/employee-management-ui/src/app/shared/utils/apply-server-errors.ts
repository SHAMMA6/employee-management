import { AbstractControl } from '@angular/forms';

import { ProblemDetails, toProblemDetails } from '../../core/models/problem-details';

/** The error key a control gets for a server-side message; templates show `control.errors?.['server']`. */
export const SERVER_ERROR_KEY = 'server';

/**
 * Maps a 400/409 ProblemDetails `errors` dictionary (camelCase keys, PLAN §6.6) onto form controls, e.g. a duplicate
 * National ID appears under the nationalId field. The server message is cleared automatically when the user edits
 * the field (Angular re-runs validators on change). Returns the messages that matched no control, so the caller can
 * show them as a form-level error.
 */
export function applyServerErrors(form: AbstractControl, error: ProblemDetails | unknown): string[] {
  const problem = isProblem(error) ? error : toProblemDetails(error);
  const unmatched: string[] = [];

  for (const [key, messages] of Object.entries(problem?.errors ?? {})) {
    const message = messages.find((text) => text.trim().length > 0);
    if (!message) {
      continue;
    }
    const control = findControl(form, key);
    if (control) {
      control.setErrors({ ...(control.errors ?? {}), [SERVER_ERROR_KEY]: message });
      control.markAsTouched();
    } else {
      unmatched.push(message);
    }
  }
  return unmatched;
}

function findControl(form: AbstractControl, key: string): AbstractControl | null {
  if (!key) {
    return null;
  }
  // Keys are camelCase property paths ('dateOfBirth', 'address.city'); tolerate PascalCase too.
  return form.get(key) ?? form.get(key.split('.').map(camelCase).join('.'));
}

function camelCase(segment: string): string {
  return segment.length > 0 ? segment[0].toLowerCase() + segment.slice(1) : segment;
}

function isProblem(value: unknown): value is ProblemDetails {
  return value !== null && typeof value === 'object' && 'errors' in value && !('headers' in value);
}
