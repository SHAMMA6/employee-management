import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatMenuModule } from '@angular/material/menu';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatSortModule, Sort, SortDirection as MatSortDirection } from '@angular/material/sort';
import { MatTableModule } from '@angular/material/table';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ActivatedRoute, Params, Router, RouterLink } from '@angular/router';
import { debounceTime, distinctUntilChanged, map } from 'rxjs';

import { inlineErrors } from '../../../core/http/http-context.tokens';
import { EmployeeListItem, Role, SortDirection } from '../../../core/models/api.models';
import { BreakpointService } from '../../../core/services/breakpoint.service';
import { EmptyStateComponent } from '../../../shared/ui/empty-state.component';
import { ErrorPanelComponent } from '../../../shared/ui/error-panel.component';
import { PageHeaderComponent } from '../../../shared/ui/page-header.component';
import { SkeletonComponent } from '../../../shared/ui/skeleton.component';
import { StatusChipComponent } from '../../../shared/ui/status-chip.component';
import { createLoader } from '../../../shared/utils/loader';
import {
  EMPLOYEE_SORT_FIELDS,
  EmployeeListQuery,
  EmployeesApi,
  EmployeeSortField,
  EmployeeStatusFilter,
} from '../data/employees.api';
import { EmployeeActionsService } from './employee-actions.service';

export const PAGE_SIZES = [10, 25, 50, 100];
const DEFAULT_SORT: EmployeeSortField = 'lastName';

interface ListState {
  page: number;
  pageSize: number;
  sortBy: EmployeeSortField;
  sortDirection: SortDirection;
  search: string;
  status: EmployeeStatusFilter | null;
  role: Role | null;
}

/**
 * Employee list (spec §4.1: search, filter, sort and paginate; PLAN §9.4). Paging, sorting and filtering run on the
 * server; the state lives in the URL so Back from a details page returns to the same page. Desktop shows a table,
 * handsets show cards (spec §10).
 */
@Component({
  selector: 'app-employee-list',
  imports: [
    NgTemplateOutlet,
    ReactiveFormsModule,
    RouterLink,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatMenuModule,
    MatPaginatorModule,
    MatProgressBarModule,
    MatSelectModule,
    MatSortModule,
    MatTableModule,
    MatTooltipModule,
    EmptyStateComponent,
    ErrorPanelComponent,
    PageHeaderComponent,
    SkeletonComponent,
    StatusChipComponent,
  ],
  templateUrl: './employee-list.component.html',
  styleUrl: './employee-list.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EmployeeListComponent {
  private readonly api = inject(EmployeesApi);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  protected readonly actions = inject(EmployeeActionsService);
  protected readonly breakpoints = inject(BreakpointService);

  protected readonly pageSizes = PAGE_SIZES;
  protected readonly columns = [
    'employeeNumber',
    'lastName',
    'email',
    'phoneNumber',
    'nationalId',
    'age',
    'role',
    'isActive',
    'actions',
  ];
  protected readonly sortOptions: { value: EmployeeSortField; label: string }[] = [
    { value: 'lastName', label: 'Name' },
    { value: 'employeeNumber', label: 'Employee number' },
    { value: 'email', label: 'Email' },
    { value: 'phoneNumber', label: 'Phone' },
    { value: 'isActive', label: 'Status' },
  ];

  protected readonly state = signal<ListState>(readState(this.route.snapshot.queryParams));
  protected readonly search = new FormControl(this.state().search, { nonNullable: true });

  protected readonly employees = createLoader(this.state, (state) => this.api.list(toQuery(state), inlineErrors()));
  protected readonly page = computed(() => this.employees.value());
  protected readonly hasFilters = computed(() => {
    const state = this.state();
    return !!state.search || state.status !== null || state.role !== null;
  });

  constructor() {
    this.search.valueChanges
      .pipe(
        map((value) => value.trim()),
        debounceTime(300),
        distinctUntilChanged(),
        takeUntilDestroyed(),
      )
      .subscribe((search) => this.update({ search, page: 1 }));
  }

  protected onSort(sort: Sort): void {
    const sortBy = (sort.direction ? sort.active : DEFAULT_SORT) as EmployeeSortField;
    this.update({ sortBy, sortDirection: sort.direction || 'asc', page: 1 });
  }

  protected onSortField(sortBy: EmployeeSortField): void {
    this.update({ sortBy, page: 1 });
  }

  protected toggleSortDirection(): void {
    this.update({ sortDirection: this.state().sortDirection === 'asc' ? 'desc' : 'asc', page: 1 });
  }

  protected onPage(event: PageEvent): void {
    this.update({ page: event.pageIndex + 1, pageSize: event.pageSize });
  }

  protected onStatus(status: EmployeeStatusFilter | null): void {
    this.update({ status, page: 1 });
  }

  protected onRole(role: Role | null): void {
    this.update({ role, page: 1 });
  }

  protected goToFirstPage(): void {
    this.update({ page: 1 });
  }

  protected readonly trackById = (_index: number, employee: EmployeeListItem): string => employee.id;

  protected clearFilters(): void {
    this.search.setValue('', { emitEvent: false });
    this.update({ search: '', status: null, role: null, page: 1 });
  }

  protected matDirection(): MatSortDirection {
    return this.state().sortDirection;
  }

  protected setActive(employee: EmployeeListItem, isActive: boolean): void {
    this.actions.setActive(employee, isActive).subscribe(() => this.employees.reload());
  }

  protected resetPassword(employee: EmployeeListItem): void {
    this.actions.resetPassword(employee).subscribe();
  }

  protected remove(employee: EmployeeListItem): void {
    this.actions.delete(employee).subscribe(() => {
      // Step back a page when the last row of a page was deleted.
      const current = this.page();
      if (current && current.items.length === 1 && this.state().page > 1) {
        this.update({ page: this.state().page - 1 });
      } else {
        this.employees.reload();
      }
    });
  }

  private update(changes: Partial<ListState>): void {
    const next = { ...this.state(), ...changes };
    this.state.set(next);
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: toParams(next),
      replaceUrl: true,
    });
  }
}

function toQuery(state: ListState): EmployeeListQuery {
  return {
    page: state.page,
    pageSize: state.pageSize,
    sortBy: state.sortBy,
    sortDirection: state.sortDirection,
    search: state.search || undefined,
    status: state.status,
    role: state.role,
  };
}

/** Only non-default values go into the URL. */
function toParams(state: ListState): Params {
  return {
    page: state.page > 1 ? state.page : null,
    pageSize: state.pageSize !== PAGE_SIZES[0] ? state.pageSize : null,
    sortBy: state.sortBy !== DEFAULT_SORT ? state.sortBy : null,
    sortDirection: state.sortDirection !== 'asc' ? state.sortDirection : null,
    search: state.search || null,
    status: state.status,
    role: state.role,
  };
}

/** Reads the list state from the URL, ignoring anything the API would reject. */
export function readState(params: Params): ListState {
  const page = Number(params['page']);
  const pageSize = Number(params['pageSize']);
  const sortBy = params['sortBy'] as EmployeeSortField;
  return {
    page: Number.isInteger(page) && page > 0 ? page : 1,
    pageSize: PAGE_SIZES.includes(pageSize) ? pageSize : PAGE_SIZES[0],
    sortBy: EMPLOYEE_SORT_FIELDS.includes(sortBy) ? sortBy : DEFAULT_SORT,
    sortDirection: params['sortDirection'] === 'desc' ? 'desc' : 'asc',
    search: typeof params['search'] === 'string' ? params['search'].slice(0, 100) : '',
    status: params['status'] === 'active' || params['status'] === 'inactive' ? params['status'] : null,
    role: params['role'] === 'Admin' || params['role'] === 'Employee' ? params['role'] : null,
  };
}
