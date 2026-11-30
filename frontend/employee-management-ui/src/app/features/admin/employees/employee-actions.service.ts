import { inject, Injectable } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { catchError, concatMap, EMPTY, filter, map, Observable, of, tap } from 'rxjs';

import { AuthService } from '../../../core/auth/auth.service';
import { EmployeeDetails, EmployeeListItem } from '../../../core/models/api.models';
import { NotificationService } from '../../../core/services/notification.service';
import { ConfirmDialogService } from '../../../shared/ui/confirm-dialog.component';
import { EmployeesApi } from '../data/employees.api';
import { openTempPasswordDialog } from './temp-password-dialog.component';

type EmployeeRef = Pick<EmployeeListItem, 'id' | 'fullName' | 'email' | 'employeeNumber' | 'isActive'>;

/**
 * Row actions shared by the employee list and details pages: confirm → call the API → toast (spec §4.1:
 * "confirmation dialog and clear feedback"). Each method emits once on success and completes without emitting when
 * the admin cancels. API failures are toasted by the error interceptor with the server's message (e.g. the
 * last-admin guard) and also complete without emitting.
 */
@Injectable({ providedIn: 'root' })
export class EmployeeActionsService {
  private readonly api = inject(EmployeesApi);
  private readonly confirmDialog = inject(ConfirmDialogService);
  private readonly dialog = inject(MatDialog);
  private readonly notifications = inject(NotificationService);
  private readonly auth = inject(AuthService);

  /** The signed-in admin cannot delete or deactivate their own profile (D-28); the API enforces it too. */
  isSelf(employee: Pick<EmployeeListItem, 'id'>): boolean {
    return this.auth.user()?.employeeId === employee.id;
  }

  setActive(employee: EmployeeRef, isActive: boolean): Observable<EmployeeDetails> {
    const confirmed = isActive
      ? of(true)
      : this.confirmDialog.confirm({
          title: `Deactivate ${employee.fullName}?`,
          message: 'They will no longer be able to sign in or check in until an administrator activates them again.',
          details: ['Any open sessions are signed out.', 'Their profile, attendance and audit history are kept.'],
          confirmText: 'Deactivate',
          tone: 'danger',
          icon: 'person_off',
        });

    return confirmed.pipe(
      filter(Boolean),
      concatMap(() => this.api.setStatus(employee.id, isActive).pipe(catchError(() => EMPTY))),
      tap(() =>
        this.notifications.success(
          isActive ? `${employee.fullName} was activated.` : `${employee.fullName} was deactivated.`,
        ),
      ),
    );
  }

  resetPassword(employee: EmployeeRef): Observable<void> {
    return this.confirmDialog
      .confirm({
        title: `Reset the password of ${employee.fullName}?`,
        message: 'A new temporary password is generated and shown once. The employee must change it at next sign-in.',
        details: ['The current password stops working immediately.', 'Open sessions are signed out.'],
        confirmText: 'Reset password',
        icon: 'lock_reset',
      })
      .pipe(
        filter(Boolean),
        concatMap(() => this.api.resetPassword(employee.id).pipe(catchError(() => EMPTY))),
        concatMap((response) =>
          openTempPasswordDialog(this.dialog, {
            employeeName: employee.fullName,
            userName: employee.employeeNumber,
            email: employee.email,
            temporaryPassword: response.temporaryPassword,
            reason: 'reset',
          }),
        ),
        tap(() => this.notifications.success(`The password of ${employee.fullName} was reset.`)),
        map(() => undefined),
      );
  }

  delete(employee: EmployeeRef): Observable<void> {
    return this.confirmDialog
      .confirm({
        title: `Delete ${employee.fullName}?`,
        message: `${employee.fullName} (${employee.employeeNumber}) will be removed from every list and can no longer sign in.`,
        details: [
          'Attendance records and the audit trail are kept for reporting.',
          'Their National ID and email stay reserved.',
          'If they may come back, deactivate them instead.',
        ],
        confirmText: 'Delete employee',
        tone: 'danger',
        icon: 'delete',
      })
      .pipe(
        filter(Boolean),
        concatMap(() => this.api.delete(employee.id).pipe(catchError(() => EMPTY))),
        tap(() => this.notifications.success(`${employee.fullName} was deleted.`)),
        map(() => undefined),
      );
  }
}
