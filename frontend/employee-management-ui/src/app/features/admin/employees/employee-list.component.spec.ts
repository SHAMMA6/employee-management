import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, fakeAsync, TestBed, tick } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';

import { BreakpointService } from '../../../core/services/breakpoint.service';
import { NotificationService } from '../../../core/services/notification.service';
import { employeeItem, fakeBreakpoints, paged } from '../../../testing/admin-fixtures';
import { EmployeeListComponent, readState } from './employee-list.component';

describe('EmployeeListComponent', () => {
  let fixture: ComponentFixture<EmployeeListComponent>;
  let http: HttpTestingController;
  let breakpoints: ReturnType<typeof fakeBreakpoints>;

  function setup(queryParams: Record<string, string> = {}): void {
    breakpoints = fakeBreakpoints(false);
    TestBed.configureTestingModule({
      imports: [EmployeeListComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideNoopAnimations(),
        { provide: BreakpointService, useValue: breakpoints.service },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { queryParams, queryParamMap: convertToParamMap(queryParams) } },
        },
        {
          provide: NotificationService,
          useValue: jasmine.createSpyObj<NotificationService>('NotificationService', ['success', 'error', 'info']),
        },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);
    fixture = TestBed.createComponent(EmployeeListComponent);
    fixture.detectChanges();
  }

  afterEach(() => http.verify());

  function pending(): TestRequest {
    return http.expectOne((req) => req.url === '/api/employees');
  }

  function element(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  const rows = [
    employeeItem(),
    employeeItem({ id: 'e2', fullName: 'Omar Saleh', employeeNumber: 'EMP-00003', isActive: false }),
  ];

  it('Desktop_RendersATableWithMaskedNationalIds', () => {
    setup();
    pending().flush(paged(rows));
    fixture.detectChanges();

    expect(element().querySelector('table[mat-table]')).not.toBeNull();
    expect(element().querySelector('ul.cards')).toBeNull();
    expect(element().querySelectorAll('tr[mat-row]').length).toBe(2);
    expect(element().textContent).toContain('••••••••4567');
    expect(element().textContent).not.toContain('784');
  });

  it('Handset_RendersCardsInsteadOfTheTable', () => {
    setup();
    breakpoints.isHandset.set(true);
    pending().flush(paged(rows));
    fixture.detectChanges();

    expect(element().querySelector('table[mat-table]')).toBeNull();
    expect(element().querySelectorAll('ul.cards > li').length).toBe(2);
    expect(element().textContent).toContain('Omar Saleh');
  });

  it('FirstLoad_SendsDefaultPagingAndSort', () => {
    setup();
    const request = pending();
    expect(request.request.params.get('page')).toBe('1');
    expect(request.request.params.get('pageSize')).toBe('10');
    expect(request.request.params.get('sortBy')).toBe('lastName');
    expect(request.request.params.get('sortDirection')).toBe('asc');
    expect(request.request.params.has('search')).toBeFalse();
    request.flush(paged([]));
  });

  it('UrlState_IsRestoredIntoTheQuery', () => {
    setup({
      page: '3',
      pageSize: '25',
      sortBy: 'email',
      sortDirection: 'desc',
      search: 'lay',
      status: 'inactive',
      role: 'Admin',
    });
    const request = pending();
    const params = request.request.params;
    expect(params.get('page')).toBe('3');
    expect(params.get('pageSize')).toBe('25');
    expect(params.get('sortBy')).toBe('email');
    expect(params.get('sortDirection')).toBe('desc');
    expect(params.get('search')).toBe('lay');
    expect(params.get('status')).toBe('inactive');
    expect(params.get('role')).toBe('Admin');
    request.flush(paged([]));
  });

  it('Search_IsDebouncedAndResetsToTheFirstPage', fakeAsync(() => {
    setup({ page: '2' });
    pending().flush(paged(rows, { page: 2, totalCount: 12, totalPages: 2 }));
    fixture.detectChanges();

    const input = element().querySelector<HTMLInputElement>('input[type="search"]')!;
    input.value = 'Lay';
    input.dispatchEvent(new Event('input'));
    tick(299);
    fixture.detectChanges();
    http.expectNone((req) => req.url === '/api/employees');

    tick(1);
    fixture.detectChanges();
    const request = pending();
    expect(request.request.params.get('search')).toBe('Lay');
    expect(request.request.params.get('page')).toBe('1');
    request.flush(paged([]));
  }));

  it('NoEmployees_ShowsTheEmptyStateWithACreateAction', () => {
    setup();
    pending().flush(paged([]));
    fixture.detectChanges();

    expect(element().textContent).toContain('No employees yet');
    expect(element().querySelector('a[href="/admin/employees/new"]')).not.toBeNull();
  });

  it('ServerError_ShowsTheErrorPanelAndRetryReloads', () => {
    setup();
    pending().flush({ detail: 'Database unavailable.' }, { status: 503, statusText: 'Unavailable' });
    fixture.detectChanges();

    expect(element().querySelector('app-error-panel')?.textContent).toContain('Database unavailable.');
    element().querySelector<HTMLButtonElement>('app-error-panel button')!.click();
    fixture.detectChanges();
    pending().flush(paged(rows));
  });
});

describe('readState', () => {
  it('ReadState_IgnoresValuesTheApiWouldReject', () => {
    const state = readState({
      page: '-2',
      pageSize: '7',
      sortBy: 'password',
      sortDirection: 'sideways',
      status: 'gone',
      role: 'Root',
    });
    expect(state).toEqual({
      page: 1,
      pageSize: 10,
      sortBy: 'lastName',
      sortDirection: 'asc',
      search: '',
      status: null,
      role: null,
    });
  });
});
