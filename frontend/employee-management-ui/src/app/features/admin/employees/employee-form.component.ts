import { HttpErrorResponse, HttpStatusCode } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  ElementRef,
  HostListener,
  inject,
  input,
  OnInit,
  signal,
} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { Router, RouterLink } from '@angular/router';
import { concatMap, map, Observable } from 'rxjs';

import { HasUnsavedChanges } from '../../../core/guards/unsaved-changes.guard';
import { inlineErrors } from '../../../core/http/http-context.tokens';
import { EmployeeDetails, Role } from '../../../core/models/api.models';
import { problemCode, problemMessage, toProblemDetails } from '../../../core/models/problem-details';
import { NotificationService } from '../../../core/services/notification.service';
import { AgePipe } from '../../../shared/pipes/age.pipe';
import { ErrorPanelComponent } from '../../../shared/ui/error-panel.component';
import { PageHeaderComponent } from '../../../shared/ui/page-header.component';
import { SkeletonComponent } from '../../../shared/ui/skeleton.component';
import { applyServerErrors } from '../../../shared/utils/apply-server-errors';
import { parseDateOnly, toDateOnly } from '../../../shared/utils/date-only';
import { EmployeesApi } from '../data/employees.api';
import {
  dateOfBirthBounds,
  dateOfBirthValidator,
  MAX_AGE,
  MIN_AGE,
  NAME_MAX_LENGTH,
  NAME_MIN_LENGTH,
  nationalIdValidator,
  personNameValidator,
  phoneNumberValidator,
} from './employee-validators';
import { openTempPasswordDialog } from './temp-password-dialog.component';

/**
 * Create and edit an employee (spec §4.1 field validation; PLAN §9.4). Validation is mirrored for instant feedback;
 * the API stays the authority and its field errors (e.g. a duplicate National ID) appear under the matching field.
 * A stale edit (409 concurrency conflict) offers to reload the latest version.
 */
@Component({
  selector: 'app-employee-form',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    MatButtonModule,
    MatDatepickerModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressSpinnerModule,
    MatSelectModule,
    MatSlideToggleModule,
    AgePipe,
    ErrorPanelComponent,
    PageHeaderComponent,
    SkeletonComponent,
  ],
  templateUrl: './employee-form.component.html',
  styleUrl: './employee-form.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EmployeeFormComponent implements OnInit, HasUnsavedChanges {
  private readonly api = inject(EmployeesApi);
  private readonly router = inject(Router);
  private readonly dialog = inject(MatDialog);
  private readonly notifications = inject(NotificationService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  /** Route parameter (edit mode); absent when creating. */
  readonly id = input<string | undefined>(undefined);

  protected readonly limits = { NAME_MIN_LENGTH, NAME_MAX_LENGTH, MIN_AGE, MAX_AGE };
  protected readonly dobBounds = dateOfBirthBounds();
  protected readonly isEdit = computed(() => !!this.id());
  protected readonly employee = signal<EmployeeDetails | null>(null);
  protected readonly loadError = signal<string | null>(null);
  protected readonly saving = signal(false);
  protected readonly formError = signal<string | null>(null);
  protected readonly conflict = signal(false);
  private saved = false;

  protected readonly form = inject(NonNullableFormBuilder).group({
    firstName: ['', [Validators.required, personNameValidator]],
    lastName: ['', [Validators.required, personNameValidator]],
    email: ['', [Validators.required, Validators.email, Validators.maxLength(256)]],
    phoneNumber: ['', [Validators.required, phoneNumberValidator]],
    nationalId: ['', [Validators.required, nationalIdValidator]],
    dateOfBirth: new FormControl<Date | null>(null, [Validators.required, dateOfBirthValidator()]),
    role: ['Employee' as Role, Validators.required],
    isActive: [true],
  });

  private readonly roleValue = toSignal(this.form.controls.role.valueChanges, {
    initialValue: this.form.controls.role.value,
  });
  protected readonly dateOfBirth = toSignal(this.form.controls.dateOfBirth.valueChanges, { initialValue: null });
  protected readonly roleChanged = computed(() => {
    const original = this.employee();
    return !!original && original.role !== this.roleValue();
  });

  ngOnInit(): void {
    const id = this.id();
    if (id) {
      this.load(id);
    }
  }

  hasUnsavedChanges(): boolean {
    return !this.saved && this.form.dirty;
  }

  /** Also warns before closing the tab or reloading with unsaved edits. */
  @HostListener('window:beforeunload', ['$event'])
  protected onBeforeUnload(event: BeforeUnloadEvent): void {
    if (this.hasUnsavedChanges()) {
      event.preventDefault();
    }
  }

  protected retryLoad(): void {
    const id = this.id();
    if (id) {
      this.load(id);
    }
  }

  protected reloadLatest(): void {
    const id = this.id();
    if (!id) {
      return;
    }
    this.load(id, () => this.notifications.info('Loaded the latest version. Apply your changes again if needed.'));
  }

  protected submit(): void {
    this.formError.set(null);
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      this.focusFirstInvalid();
      return;
    }

    const value = this.form.getRawValue();
    const details = {
      firstName: value.firstName.trim(),
      lastName: value.lastName.trim(),
      email: value.email.trim(),
      phoneNumber: value.phoneNumber.trim(),
      nationalId: value.nationalId.trim(),
      dateOfBirth: toDateOnly(value.dateOfBirth as Date),
      role: value.role,
    };

    const current = this.employee();
    const request: Observable<EmployeeDetails> = current
      ? this.api.update(current.id, { ...details, rowVersion: current.rowVersion })
      : this.api.create({ ...details, isActive: value.isActive }).pipe(
          concatMap((response) => {
            this.markSaved();
            this.notifications.success(`${response.employee.fullName} was added.`);
            return openTempPasswordDialog(this.dialog, {
              employeeName: response.employee.fullName,
              userName: response.employee.userName,
              email: response.employee.email,
              temporaryPassword: response.temporaryPassword,
              reason: 'created',
            }).pipe(map(() => response.employee));
          }),
        );

    this.saving.set(true);
    request.subscribe({
      next: (employee) => {
        if (current) {
          this.notifications.success('Changes saved.');
        }
        this.markSaved();
        void this.router.navigate(['/admin/employees', employee.id]);
      },
      error: (error: unknown) => this.handleSaveError(error),
    });
  }

  private load(id: string, done?: () => void): void {
    this.loadError.set(null);
    this.employee.set(null);
    this.api.get(id, inlineErrors()).subscribe({
      next: (employee) => {
        this.employee.set(employee);
        this.conflict.set(false);
        this.formError.set(null);
        this.form.reset({
          firstName: employee.firstName,
          lastName: employee.lastName,
          email: employee.email,
          phoneNumber: employee.phoneNumber,
          nationalId: employee.nationalId,
          dateOfBirth: parseDateOnly(employee.dateOfBirth),
          role: employee.role,
          isActive: employee.isActive,
        });
        done?.();
      },
      error: (error: unknown) =>
        this.loadError.set(
          error instanceof HttpErrorResponse && error.status === HttpStatusCode.NotFound
            ? 'This employee does not exist or was deleted.'
            : problemMessage(error),
        ),
    });
  }

  private handleSaveError(error: unknown): void {
    this.saving.set(false);
    if (problemCode(error) === 'employee.concurrency_conflict') {
      this.conflict.set(true);
      return;
    }
    if (error instanceof HttpErrorResponse && error.status === HttpStatusCode.NotFound) {
      this.formError.set('This employee no longer exists. It may have been deleted by another administrator.');
      return;
    }
    const fieldCount = Object.keys(toProblemDetails(error)?.errors ?? {}).length;
    const unmatched = applyServerErrors(this.form, error);
    if (fieldCount > 0 && unmatched.length === 0) {
      this.focusFirstInvalid();
      return;
    }
    this.formError.set(unmatched[0] ?? problemMessage(error));
  }

  private markSaved(): void {
    this.saved = true;
    this.form.markAsPristine();
  }

  private focusFirstInvalid(): void {
    // Wait for the error messages to render so screen readers announce them with the focused field.
    setTimeout(() => {
      const invalid = this.host.nativeElement.querySelector<HTMLElement>(
        'input.ng-invalid, mat-select.ng-invalid, textarea.ng-invalid',
      );
      invalid?.focus();
    });
  }
}
