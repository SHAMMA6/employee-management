import { Pipe, PipeTransform } from '@angular/core';

import { calculateAge, parseDateOnly } from '../utils/date-only';

/**
 * Date of birth ('yyyy-MM-dd' or Date) → age in whole years, for live previews in forms (the API returns `age` for
 * stored employees). Not pure-by-time: pass `today` to pin the reference date.
 */
@Pipe({ name: 'age' })
export class AgePipe implements PipeTransform {
  transform(dateOfBirth: string | Date | null | undefined, today: Date = new Date()): number | null {
    const dob = dateOfBirth instanceof Date ? dateOfBirth : parseDateOnly(dateOfBirth);
    if (!dob || Number.isNaN(dob.getTime()) || dob > today) {
      return null;
    }
    return calculateAge(dob, today);
  }
}
