import { DatePipe } from '@angular/common';
import { HttpErrorResponse, HttpStatusCode } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatTooltipModule } from '@angular/material/tooltip';
import { Params, Router, RouterLink } from '@angular/router';
import { catchError, EMPTY, filter, map, Observable, of, switchMap, throwError } from 'rxjs';

import { inlineErrors } from '../../../core/http/http-context.tokens';
import { AttendanceRecord, EmployeeDetails, PagedResult } from '../../../core/models/api.models';
import { problemMessage } from '../../../core/models/problem-details';
import { NotificationService } from '../../../core/services/notification.service';
import { DurationPipe } from '../../../shared/pipes/duration.pipe';
import { ConfirmDialogService } from '../../../shared/ui/confirm-dialog.component';
import { EmptyStateComponent } from '../../../shared/ui/empty-state.component';
import { ErrorPanelComponent } from '../../../shared/ui/error-panel.component';
import { PageHeaderComponent } from '../../../shared/ui/page-header.component';
import { SecureImageComponent } from '../../../shared/ui/secure-image.component';
import { SkeletonComponent } from '../../../shared/ui/skeleton.component';
import { StatusChipComponent } from '../../../shared/ui/status-chip.component';
import { createLoader } from '../../../shared/utils/loader';
import { SIGNATURE_ACCEPT, validateSignatureFile } from '../../../shared/utils/signature-file';
import { AttendanceAdminApi } from '../data/attendance-admin.api';
import { EmployeesApi } from '../data/employees.api';
import { EmployeeActionsService } from './employee-actions.service';

const NOT_FOUND = 'This employee does not exist or was deleted.';

/**
 * Employee details (spec §4.1 view; PLAN §9.4): profile with the calculated age and masked National ID, account
 * actions, the signature (admins can upload, replace or remove it at any time: D-10) and recent attendance.
 */
@Component({
  selector: 'app-employee-details',
  imports: [
    DatePipe,
    RouterLink,
    MatButtonModule,
    MatIconModule,
    MatMenuModule,
    MatProgressSpinnerModule,
    MatTooltipModule,
    DurationPipe,
    EmptyStateComponent,
    ErrorPanelComponent,
    PageHeaderComponent,
    SecureImageComponent,
    SkeletonComponent,
    StatusChipComponent,
  ],
  templateUrl: './employee-details.component.html',
  styleUrl: './employee-details.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EmployeeDetailsComponent {
  private readonly api = inject(EmployeesApi);
  private readonly attendanceApi = inject(AttendanceAdminApi);
  private readonly router = inject(Router);
  private readonly confirmDialog = inject(ConfirmDialogService);
  private readonly notifications = inject(NotificationService);
  protected readonly actions = inject(EmployeeActionsService);

  readonly id = input.required<string>();

  protected readonly accept = SIGNATURE_ACCEPT;
  protected readonly employee = createLoader(this.id, (id) =>
    this.api.get(id, inlineErrors()).pipe(catchError((error: unknown) => throwError(() => notFoundAware(error)))),
  );
  protected readonly recent = createLoader(this.id, (employeeId) =>
    this.attendanceApi.history(
      { employeeId, page: 1, pageSize: 5, sortBy: 'attendanceDate', sortDirection: 'desc' },
      inlineErrors(),
    ),
  );

  protected readonly isSelf = computed(() => {
    const employee = this.employee.value();
    return !!employee && this.actions.isSelf(employee);
  });
  protected readonly signatureVersion = signal(0);
  protected readonly uploading = signal(false);
  protected readonly signatureError = signal<string | null>(null);

  protected setActive(employee: EmployeeDetails, isActive: boolean): void {
    this.actions.setActive(employee, isActive).subscribe((updated) => this.employee.set(updated));
  }

  protected resetPassword(employee: EmployeeDetails): void {
    this.actions.resetPassword(employee).subscribe();
  }

  protected remove(employee: EmployeeDetails): void {
    this.actions.delete(employee).subscribe(() => void this.router.navigate(['/admin/employees']));
  }

  protected onFileSelected(employee: EmployeeDetails, input: HTMLInputElement): void {
    const file = input.files?.[0];
    input.value = '';
    if (!file) {
      return;
    }
    const invalid = validateSignatureFile(file);
    this.signatureError.set(invalid);
    if (invalid) {
      return;
    }

    const confirmed: Observable<boolean> = employee.hasSignature
      ? this.confirmDialog.confirm({
          title: 'Replace the signature?',
          message: `The current signature of ${employee.fullName} is replaced with "${file.name}".`,
          confirmText: 'Replace',
          icon: 'draw',
        })
      : of(true);

    confirmed
      .pipe(
        filter(Boolean),
        switchMap(() => {
          this.uploading.set(true);
          return this.api.uploadSignature(employee.id, file).pipe(
            catchError((error: unknown) => {
              this.signatureError.set(problemMessage(error));
              this.uploading.set(false);
              return EMPTY;
            }),
          );
        }),
      )
      .subscribe((info) => {
        this.uploading.set(false);
        this.employee.set({ ...employee, hasSignature: info.hasSignature, updatedAtUtc: info.updatedAtUtc });
        this.signatureVersion.update((version) => version + 1);
        this.notifications.success(employee.hasSignature ? 'Signature replaced.' : 'Signature uploaded.');
      });
  }

  protected removeSignature(employee: EmployeeDetails): void {
    this.confirmDialog
      .confirm({
        title: 'Remove the signature?',
        message: `The signature of ${employee.fullName} is deleted. They can then upload or draw a new one themselves.`,
        confirmText: 'Remove',
        tone: 'danger',
        icon: 'ink_eraser',
      })
      .pipe(
        filter(Boolean),
        switchMap(() => this.api.removeSignature(employee.id).pipe(catchError(() => EMPTY))),
        map(() => undefined),
      )
      .subscribe(() => {
        this.signatureError.set(null);
        this.employee.set({ ...employee, hasSignature: false });
        this.notifications.success('Signature removed.');
      });
  }

  protected onSignatureMissing(employee: EmployeeDetails): void {
    // The file is gone although the list said otherwise (e.g. removed in another tab): show the upload state.
    if (employee.hasSignature) {
      this.employee.set({ ...employee, hasSignature: false });
    }
  }

  protected signatureUrl(id: string): string {
    return this.api.signatureUrl(id);
  }

  protected historyLink(employee: EmployeeDetails): Params {
    return { tab: 'history', employeeId: employee.id, employeeName: employee.fullName };
  }

  protected recentItems(page: PagedResult<AttendanceRecord> | null): AttendanceRecord[] {
    return page?.items ?? [];
  }
}

function notFoundAware(error: unknown): unknown {
  return error instanceof HttpErrorResponse && error.status === HttpStatusCode.NotFound ? { detail: NOT_FOUND } : error;
}
