import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import {
  AbstractControl,
  NonNullableFormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  ValidatorFn,
  Validators,
} from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialog, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Observable } from 'rxjs';

import { AttendanceRecord } from '../../../core/models/api.models';
import { problemCode, problemMessage } from '../../../core/models/problem-details';
import { NotificationService } from '../../../core/services/notification.service';
import { DurationPipe } from '../../../shared/pipes/duration.pipe';
import { applyServerErrors } from '../../../shared/utils/apply-server-errors';
import { AttendanceAdminApi } from '../data/attendance-admin.api';

export const REASON_MIN_LENGTH = 5;
export const REASON_MAX_LENGTH = 250;
const TIME_PATTERN = /^([01]\d|2[0-3]):[0-5]\d(:[0-5]\d)?$/;

/** Check-out (when given) must be after check-in (PLAN §7.3); the API checks it again. */
export const checkOutAfterCheckInValidator: ValidatorFn = (group: AbstractControl): ValidationErrors | null => {
  const checkIn = group.get('checkInLocal')?.value as string;
  const checkOut = group.get('checkOutLocal')?.value as string;
  if (!checkIn || !checkOut || !TIME_PATTERN.test(checkIn) || !TIME_PATTERN.test(checkOut)) {
    return null;
  }
  return normalize(checkOut) > normalize(checkIn) ? null : { checkOutBeforeCheckIn: true };
};

/** Trims "HH:mm:ss" to "HH:mm" (time inputs may add seconds); lexical order equals time order for HH:mm. */
function normalize(time: string): string {
  return time.slice(0, 5);
}

/**
 * Attendance correction (PLAN §7.3, Should): new local times on the record's own date and a required reason. The
 * server recomputes worked minutes and the Present/Late status, and writes the AttendanceCorrected audit entry.
 */
@Component({
  selector: 'app-correction-dialog',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatDialogModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressSpinnerModule,
    DurationPipe,
  ],
  templateUrl: './correction-dialog.component.html',
  styles: `
    .summary {
      margin-top: 0;
      color: var(--mat-sys-on-surface-variant);
    }
    .row {
      display: grid;
      grid-template-columns: repeat(2, minmax(0, 1fr));
      gap: 0 16px;
    }
    @media (max-width: 599.98px) {
      .row {
        grid-template-columns: minmax(0, 1fr);
      }
    }
    mat-form-field {
      width: 100%;
    }
    .form-error {
      margin: 0;
      color: var(--app-danger);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CorrectionDialogComponent {
  protected readonly record = inject<AttendanceRecord>(MAT_DIALOG_DATA);
  private readonly api = inject(AttendanceAdminApi);
  private readonly notifications = inject(NotificationService);
  private readonly dialogRef = inject<MatDialogRef<CorrectionDialogComponent, AttendanceRecord>>(MatDialogRef);

  protected readonly limits = { REASON_MIN_LENGTH, REASON_MAX_LENGTH };
  protected readonly busy = signal(false);
  protected readonly formError = signal<string | null>(null);

  protected readonly form = inject(NonNullableFormBuilder).group(
    {
      checkInLocal: [this.record.checkInLocal, [Validators.required, Validators.pattern(TIME_PATTERN)]],
      checkOutLocal: [this.record.checkOutLocal ?? '', [Validators.pattern(TIME_PATTERN)]],
      reason: [
        '',
        [
          Validators.required,
          (control: AbstractControl): ValidationErrors | null => {
            const length = (control.value as string).trim().length;
            return length > 0 && (length < REASON_MIN_LENGTH || length > REASON_MAX_LENGTH)
              ? { reasonLength: true }
              : null;
          },
        ],
      ],
    },
    { validators: checkOutAfterCheckInValidator },
  );

  protected submit(): void {
    this.formError.set(null);
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const value = this.form.getRawValue();
    this.setBusy(true);
    this.api
      .correct(this.record.id, {
        checkInLocal: normalize(value.checkInLocal),
        checkOutLocal: value.checkOutLocal ? normalize(value.checkOutLocal) : null,
        reason: value.reason.trim(),
        rowVersion: this.record.rowVersion,
      })
      .subscribe({
        next: (updated) => {
          this.notifications.success(`Attendance of ${updated.employeeName} on ${updated.attendanceDate} corrected.`);
          this.dialogRef.close(updated);
        },
        error: (error: unknown) => {
          this.setBusy(false);
          if (problemCode(error) === 'attendance.concurrency_conflict') {
            this.formError.set('This record was changed by someone else. Close this dialog to reload and try again.');
            return;
          }
          const unmatched = applyServerErrors(this.form, error);
          if (unmatched.length > 0 || !this.form.invalid) {
            this.formError.set(unmatched[0] ?? problemMessage(error));
          }
        },
      });
  }

  /** While saving, Escape and backdrop clicks can't close the dialog (the Cancel button is disabled too). */
  private setBusy(busy: boolean): void {
    this.busy.set(busy);
    this.dialogRef.disableClose = busy;
  }
}

/** Opens the dialog; emits the corrected record, or undefined when cancelled. */
export function openCorrectionDialog(
  dialog: MatDialog,
  record: AttendanceRecord,
): Observable<AttendanceRecord | undefined> {
  return dialog
    .open<CorrectionDialogComponent, AttendanceRecord, AttendanceRecord>(CorrectionDialogComponent, {
      data: record,
      width: '520px',
      maxWidth: 'calc(100vw - 32px)',
      autoFocus: 'first-tabbable',
      restoreFocus: true,
    })
    .afterClosed();
}
