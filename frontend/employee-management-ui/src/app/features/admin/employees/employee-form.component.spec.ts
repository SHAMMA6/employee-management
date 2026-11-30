import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNativeDateAdapter } from '@angular/material/core';
import { MatDialog } from '@angular/material/dialog';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { provideRouter, Router } from '@angular/router';
import { of } from 'rxjs';

import { NotificationService } from '../../../core/services/notification.service';
import { employeeDetails } from '../../../testing/admin-fixtures';
import { problem } from '../../../testing/auth-fixtures';
import { EmployeeFormComponent } from './employee-form.component';

describe('EmployeeFormComponent', () => {
  let fixture: ComponentFixture<EmployeeFormComponent>;
  let http: HttpTestingController;
  let router: Router;
  let dialog: jasmine.SpyObj<MatDialog>;

  function setup(id?: string): void {
    dialog = jasmine.createSpyObj<MatDialog>('MatDialog', ['open']);
    dialog.open.and.returnValue({ afterClosed: () => of(true) } as never);
    TestBed.configureTestingModule({
      imports: [EmployeeFormComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideNoopAnimations(),
        provideNativeDateAdapter(),
        {
          provide: NotificationService,
          useValue: jasmine.createSpyObj<NotificationService>('NotificationService', ['success', 'error', 'info']),
        },
      ],
    });
    TestBed.overrideProvider(MatDialog, { useValue: dialog });
    http = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    spyOn(router, 'navigate').and.resolveTo(true);
    fixture = TestBed.createComponent(EmployeeFormComponent);
    if (id) {
      fixture.componentRef.setInput('id', id);
    }
    fixture.detectChanges();
  }

  afterEach(() => http.verify());

  function element(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function type(name: string, value: string): void {
    const input = element().querySelector<HTMLInputElement>(`input[formControlName="${name}"]`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  function fillValidForm(): void {
    type('firstName', 'ليلى');
    type('lastName', 'Haddad');
    type('email', 'layla@example.com');
    type('phoneNumber', '050 123 4567');
    type('nationalId', '784-1995-1234456-7');
    type('dateOfBirth', '3/14/1995');
    fixture.detectChanges();
  }

  function submit(): void {
    element().querySelector('form')!.dispatchEvent(new Event('submit'));
    fixture.detectChanges();
  }

  it('InvalidForm_ShowsFieldErrorsAndSendsNothing', () => {
    setup();
    type('firstName', 'L');
    type('phoneNumber', 'call me');
    submit();

    expect(element().textContent).toContain('Use 2 to 50 characters.');
    expect(element().textContent).toContain('Enter a valid phone number.');
    expect(element().textContent).toContain('Last name is required.');
    expect(element().textContent).toContain('Date of birth is required.');
    http.expectNone('/api/employees');
  });

  it('ValidCreate_PostsTrimmedValuesWithADateOnlyBirthDate', () => {
    setup();
    fillValidForm();
    submit();

    const request = http.expectOne('/api/employees');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({
      firstName: 'ليلى',
      lastName: 'Haddad',
      email: 'layla@example.com',
      phoneNumber: '050 123 4567',
      nationalId: '784-1995-1234456-7',
      dateOfBirth: '1995-03-14',
      role: 'Employee',
      isActive: true,
    });
    request.flush({ employee: employeeDetails({ id: 'new-id' }), temporaryPassword: 'Tmp#Pass-12345' });

    expect(dialog.open).toHaveBeenCalled();
    expect(router.navigate).toHaveBeenCalledWith(['/admin/employees', 'new-id']);
    expect(fixture.componentInstance.hasUnsavedChanges()).toBeFalse();
  });

  it('DuplicateNationalId_ShowsTheServerMessageUnderTheField', () => {
    setup();
    fillValidForm();
    submit();

    const message = 'An employee with this National ID already exists.';
    http
      .expectOne('/api/employees')
      .flush(problem(409, 'employee.national_id_taken', message, { nationalId: [message] }), {
        status: 409,
        statusText: 'Conflict',
      });
    fixture.detectChanges();

    const field = element().querySelector('input[formControlName="nationalId"]')!.closest('mat-form-field')!;
    expect(field.textContent).toContain(message);
    expect(element().querySelector('.form-error')).toBeNull();
    expect(router.navigate).not.toHaveBeenCalled();
  });

  it('LastAdminConflict_ShowsAFormLevelMessage', () => {
    setup('e1');
    http.expectOne('/api/employees/e1').flush(employeeDetails({ role: 'Admin' }));
    fixture.detectChanges();

    submit();
    const message = 'At least one active administrator is required.';
    http.expectOne('/api/employees/e1').flush(problem(409, 'employee.last_admin', message), {
      status: 409,
      statusText: 'Conflict',
    });
    fixture.detectChanges();

    expect(element().querySelector('.form-error')?.textContent).toContain(message);
  });

  it('StaleEdit_OffersReloadLatestAndReloadsTheEmployee', () => {
    setup('e1');
    http.expectOne('/api/employees/e1').flush(employeeDetails());
    fixture.detectChanges();

    type('lastName', 'Haddad-Saleh');
    submit();
    const update = http.expectOne('/api/employees/e1');
    expect(update.request.method).toBe('PUT');
    expect(update.request.body.rowVersion).toBe('AAAAAAAAB9E=');
    update.flush(problem(409, 'employee.concurrency_conflict', 'This employee was changed by someone else.'), {
      status: 409,
      statusText: 'Conflict',
    });
    fixture.detectChanges();

    const banner = element().querySelector('.banner')!;
    expect(banner.textContent).toContain('changed by someone else');
    banner.querySelector('button')!.click();
    http.expectOne('/api/employees/e1').flush(employeeDetails({ lastName: 'Saleh', rowVersion: 'AAAAAAAAB+A=' }));
    fixture.detectChanges();

    expect(element().querySelector('.banner')).toBeNull();
    expect(element().querySelector<HTMLInputElement>('input[formControlName="lastName"]')!.value).toBe('Saleh');
  });

  it('Edit_ShowsTheFullNationalIdOnlyInTheForm', () => {
    setup('e1');
    http.expectOne('/api/employees/e1').flush(employeeDetails());
    fixture.detectChanges();

    expect(element().querySelector<HTMLInputElement>('input[formControlName="nationalId"]')!.value).toBe(
      '784199512344567',
    );
    expect(fixture.componentInstance.hasUnsavedChanges()).toBeFalse();
  });
});
