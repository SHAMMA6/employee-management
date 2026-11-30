import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';

import { AuthService } from '../../../core/auth/auth.service';
import { NotificationService } from '../../../core/services/notification.service';
import { ConfirmDialogData, ConfirmDialogService } from '../../../shared/ui/confirm-dialog.component';
import { employeeDetails, employeeItem } from '../../../testing/admin-fixtures';
import { ADMIN_USER, problem } from '../../../testing/auth-fixtures';
import { EmployeeActionsService } from './employee-actions.service';

describe('EmployeeActionsService', () => {
  let service: EmployeeActionsService;
  let http: HttpTestingController;
  let confirm: jasmine.Spy<(data: ConfirmDialogData) => ReturnType<ConfirmDialogService['confirm']>>;
  let notifications: jasmine.SpyObj<NotificationService>;
  let dialog: jasmine.SpyObj<MatDialog>;

  beforeEach(() => {
    notifications = jasmine.createSpyObj<NotificationService>('NotificationService', ['success', 'error', 'info']);
    dialog = jasmine.createSpyObj<MatDialog>('MatDialog', ['open']);
    dialog.open.and.returnValue({ afterClosed: () => of(true) } as never);
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: NotificationService, useValue: notifications },
        { provide: MatDialog, useValue: dialog },
      ],
    });
    service = TestBed.inject(EmployeeActionsService);
    http = TestBed.inject(HttpTestingController);
    confirm = spyOn(TestBed.inject(ConfirmDialogService), 'confirm');
  });

  afterEach(() => http.verify());

  const layla = employeeItem();

  it('Delete_Cancelled_SendsNothing', () => {
    confirm.and.returnValue(of(false));
    let emitted = false;
    service.delete(layla).subscribe(() => (emitted = true));

    http.expectNone('/api/employees/e1');
    expect(emitted).toBeFalse();
    expect(notifications.success).not.toHaveBeenCalled();
  });

  it('Delete_ConfirmationNamesTheEmployeeAndExplainsTheSoftDelete', () => {
    confirm.and.returnValue(of(false));
    service.delete(layla).subscribe();

    const data = confirm.calls.mostRecent().args[0];
    expect(data.title).toBe('Delete Layla Haddad?');
    expect(data.tone).toBe('danger');
    expect(data.details?.join(' ')).toContain('Attendance records and the audit trail are kept');
  });

  it('Delete_Confirmed_CallsTheApiAndShowsASuccessToast', () => {
    confirm.and.returnValue(of(true));
    let emitted = false;
    service.delete(layla).subscribe(() => (emitted = true));

    const request = http.expectOne('/api/employees/e1');
    expect(request.request.method).toBe('DELETE');
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(emitted).toBeTrue();
    expect(notifications.success).toHaveBeenCalledWith('Layla Haddad was deleted.');
  });

  it('Delete_RejectedByTheServer_DoesNotEmitOrToastSuccess', () => {
    confirm.and.returnValue(of(true));
    let emitted = false;
    service.delete(layla).subscribe(() => (emitted = true));

    http
      .expectOne('/api/employees/e1')
      .flush(problem(409, 'employee.last_admin', 'At least one active administrator is required.'), {
        status: 409,
        statusText: 'Conflict',
      });

    expect(emitted).toBeFalse();
    expect(notifications.success).not.toHaveBeenCalled();
  });

  it('Activate_NeedsNoConfirmation', () => {
    let result: unknown;
    service.setActive(employeeItem({ isActive: false }), true).subscribe((value) => (result = value));

    const request = http.expectOne('/api/employees/e1/status');
    expect(request.request.method).toBe('PATCH');
    expect(request.request.body).toEqual({ isActive: true });
    request.flush(employeeDetails());

    expect(confirm).not.toHaveBeenCalled();
    expect(result).toEqual(employeeDetails());
    expect(notifications.success).toHaveBeenCalledWith('Layla Haddad was activated.');
  });

  it('ResetPassword_ShowsTheTemporaryPasswordOnce', () => {
    confirm.and.returnValue(of(true));
    service.resetPassword(layla).subscribe();

    http.expectOne('/api/employees/e1/reset-password').flush({ temporaryPassword: 'N3w#Temp-Pass9' });

    expect(dialog.open).toHaveBeenCalledTimes(1);
    const config = dialog.open.calls.mostRecent().args[1] as {
      data: { temporaryPassword: string };
      disableClose: boolean;
    };
    expect(config.data.temporaryPassword).toBe('N3w#Temp-Pass9');
    expect(config.disableClose).toBeTrue();
  });

  it('IsSelf_MatchesTheSignedInAdminsProfile', () => {
    spyOn(TestBed.inject(AuthService), 'user').and.returnValue(ADMIN_USER);
    expect(service.isSelf({ id: ADMIN_USER.employeeId! })).toBeTrue();
    expect(service.isSelf(layla)).toBeFalse();
  });
});
