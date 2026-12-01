import { HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  OnInit,
  signal,
  untracked,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { MatAutocompleteModule, MatAutocompleteSelectedEvent } from '@angular/material/autocomplete';
import { MatButtonModule } from '@angular/material/button';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatSortModule, Sort } from '@angular/material/sort';
import { MatTableModule } from '@angular/material/table';
import { MatTooltipModule } from '@angular/material/tooltip';
import { RouterLink } from '@angular/router';
import { catchError, debounceTime, distinctUntilChanged, filter, map, of, switchMap } from 'rxjs';

import { backgroundRequest, inlineErrors } from '../../../core/http/http-context.tokens';
import { AttendanceRecord, AttendanceStatus, DateOnlyString, EmployeeListItem } from '../../../core/models/api.models';
import { BreakpointService } from '../../../core/services/breakpoint.service';
import { DemoClockService } from '../../../core/services/demo-clock.service';
import { NotificationService } from '../../../core/services/notification.service';
import { DurationPipe } from '../../../shared/pipes/duration.pipe';
import { EmptyStateComponent } from '../../../shared/ui/empty-state.component';
import { ErrorPanelComponent } from '../../../shared/ui/error-panel.component';
import { SkeletonComponent } from '../../../shared/ui/skeleton.component';
import { StatusChipComponent } from '../../../shared/ui/status-chip.component';
import { addDays, parseDateOnly, toDateOnly } from '../../../shared/utils/date-only';
import { saveResponseAsFile } from '../../../shared/utils/file-download';
import { createLoader } from '../../../shared/utils/loader';
import {
  AttendanceAdminApi,
  AttendanceHistoryFilters,
  AttendanceHistoryQuery,
  AttendanceSortField,
  ExportFormat,
} from '../data/attendance-admin.api';
import { EmployeesApi } from '../data/employees.api';
import { openCorrectionDialog } from './correction-dialog.component';

const PAGE_SIZES = [10, 25, 50, 100];
/** Default range: the last 30 days (a filter convenience; the data itself is computed by the server). */
const DEFAULT_RANGE_DAYS = 30;

interface EmployeeOption {
  id: string;
  label: string;
}

/**
 * Attendance history (spec §4.1: filter by date, employee or status; identify late arrivals and missing check-outs;
 * export to Excel or CSV). Filters, sort and paging run on the server; the export uses the same filters.
 */
@Component({
  selector: 'app-attendance-history',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    MatAutocompleteModule,
    MatButtonModule,
    MatDatepickerModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatPaginatorModule,
    MatProgressBarModule,
    MatProgressSpinnerModule,
    MatSelectModule,
    MatSortModule,
    MatTableModule,
    MatTooltipModule,
    DurationPipe,
    EmptyStateComponent,
    ErrorPanelComponent,
    SkeletonComponent,
    StatusChipComponent,
  ],
  templateUrl: './attendance-history.component.html',
  styleUrl: './attendance-views.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AttendanceHistoryComponent implements OnInit {
  private readonly api = inject(AttendanceAdminApi);
  private readonly employeesApi = inject(EmployeesApi);
  private readonly dialog = inject(MatDialog);
  private readonly notifications = inject(NotificationService);
  private readonly demoClock = inject(DemoClockService);
  protected readonly breakpoints = inject(BreakpointService);

  /** Deep link from an employee's details page. */
  readonly initialEmployeeId = input<string | null>(null);
  readonly initialEmployeeName = input<string | null>(null);

  protected readonly pageSizes = PAGE_SIZES;
  protected readonly columns = [
    'attendanceDate',
    'employeeName',
    'checkIn',
    'checkOut',
    'workedMinutes',
    'status',
    'actions',
  ];

  protected readonly range = new FormGroup({
    start: new FormControl<Date | null>(null),
    end: new FormControl<Date | null>(null),
  });
  protected readonly employeeSearch = new FormControl<string | EmployeeOption>('', { nonNullable: true });
  protected readonly selectedEmployee = signal<EmployeeOption | null>(null);
  protected readonly employeeOptions = signal<EmployeeOption[]>([]);

  /** The business date the default range was built from (the server's, or the browser's until it is known). */
  private defaultsDate: DateOnlyString = toDateOnly(this.demoClock.businessToday());
  protected readonly query = signal<AttendanceHistoryQuery>(defaultQuery(this.defaultsDate));
  protected readonly history = createLoader(this.query, (query) => this.api.history(query, inlineErrors()));
  protected readonly exporting = signal<ExportFormat | null>(null);
  protected readonly canExport = computed(() => !!this.query().from && !!this.query().to);

  constructor() {
    const { from, to } = this.query();
    this.range.setValue({ start: parseDateOnly(from), end: parseDateOnly(to) }, { emitEvent: false });

    this.range.valueChanges.pipe(takeUntilDestroyed()).subscribe(({ start, end }) => {
      const valid = (date: Date | null | undefined) => !date || !Number.isNaN(date.getTime());
      // The range input emits after each end of the range; only query once the range is complete or cleared.
      if (valid(start) && valid(end) && !!start === !!end) {
        this.update({ from: start ? toDateOnly(start) : null, to: end ? toDateOnly(end) : null });
      }
    });

    this.employeeSearch.valueChanges
      .pipe(
        filter((value): value is string => typeof value === 'string'),
        map((value) => value.trim()),
        debounceTime(300),
        distinctUntilChanged(),
        switchMap((search) =>
          search.length < 2
            ? of([])
            : this.employeesApi.list({ search, pageSize: 8, sortBy: 'lastName' }, backgroundRequest()).pipe(
                map((page) => page.items.map(toOption)),
                catchError(() => of([])),
              ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((options) => this.employeeOptions.set(options));

    // The server's business date can arrive after the page opens, or move with the demo clock: an untouched default
    // range follows it, so records created at the simulated date are not filtered out.
    effect(() => {
      const businessDate = this.demoClock.businessDate();
      if (businessDate) {
        untracked(() => this.followBusinessDate(businessDate));
      }
    });
  }

  ngOnInit(): void {
    const id = this.initialEmployeeId();
    if (id) {
      const option = { id, label: this.initialEmployeeName() ?? 'Selected employee' };
      this.selectedEmployee.set(option);
      this.employeeSearch.setValue(option, { emitEvent: false });
      // Show this employee's whole history, newest first.
      this.range.reset({ start: null, end: null }, { emitEvent: false });
      this.query.update((query) => ({ ...query, employeeId: id, from: null, to: null, page: 1 }));
    }
  }

  protected displayOption(option: EmployeeOption | string | null): string {
    return typeof option === 'string' ? option : (option?.label ?? '');
  }

  protected onEmployeeSelected(event: MatAutocompleteSelectedEvent): void {
    const option = event.option.value as EmployeeOption;
    this.selectedEmployee.set(option);
    this.update({ employeeId: option.id });
  }

  protected clearEmployee(): void {
    this.selectedEmployee.set(null);
    this.employeeSearch.setValue('');
    this.employeeOptions.set([]);
    this.update({ employeeId: null });
  }

  protected onStatus(status: AttendanceStatus | null): void {
    this.update({ status });
  }

  protected onSort(sort: Sort): void {
    this.update({
      sortBy: (sort.direction ? sort.active : 'attendanceDate') as AttendanceSortField,
      sortDirection: sort.direction || 'desc',
    });
  }

  protected onPage(event: PageEvent): void {
    this.query.update((query) => ({ ...query, page: event.pageIndex + 1, pageSize: event.pageSize }));
  }

  protected resetFilters(): void {
    this.defaultsDate = toDateOnly(this.demoClock.businessToday());
    const defaults = defaultQuery(this.defaultsDate);
    this.range.setValue({ start: parseDateOnly(defaults.from), end: parseDateOnly(defaults.to) }, { emitEvent: false });
    this.selectedEmployee.set(null);
    this.employeeSearch.setValue('', { emitEvent: false });
    this.query.set({ ...defaults, pageSize: this.query().pageSize });
  }

  protected correct(record: AttendanceRecord): void {
    openCorrectionDialog(this.dialog, record).subscribe((updated) => {
      if (updated) {
        this.history.reload();
      }
    });
  }

  protected export(format: ExportFormat): void {
    const query = this.query();
    const { from, to } = query;
    if (!from || !to || this.exporting()) {
      return;
    }
    const filters: AttendanceHistoryFilters = {
      from,
      to,
      employeeId: query.employeeId,
      status: query.status,
      sortBy: query.sortBy,
      sortDirection: query.sortDirection,
    };
    this.exporting.set(format);
    this.api.export(filters, format).subscribe({
      next: (response) => {
        this.exporting.set(null);
        const name = saveResponseAsFile(response, `attendance_${compact(from)}_${compact(to)}.${format}`);
        this.notifications.success(`Exported ${name}.`);
      },
      error: (error: unknown) => {
        // The error interceptor shows the server's message (e.g. too many rows) from the blob body.
        this.exporting.set(null);
        if (!(error instanceof HttpErrorResponse)) {
          this.notifications.error('The export failed. Please try again.');
        }
      },
    });
  }

  protected readonly trackRecord = (_index: number, record: AttendanceRecord): string => record.id;

  private update(changes: Partial<AttendanceHistoryQuery>): void {
    this.query.update((query) => ({ ...query, ...changes, page: 1 }));
  }

  private followBusinessDate(businessDate: DateOnlyString): void {
    if (businessDate === this.defaultsDate) {
      return;
    }
    const previous = defaultRange(this.defaultsDate);
    const { from, to } = this.query();
    this.defaultsDate = businessDate;
    if (from !== previous.from || to !== previous.to) {
      return; // the admin chose a range (or opened one employee's whole history): keep it
    }
    const next = defaultRange(businessDate);
    this.range.setValue({ start: parseDateOnly(next.from), end: parseDateOnly(next.to) }, { emitEvent: false });
    this.update(next);
  }
}

/** The default range: the last 30 days up to and including `today`. */
function defaultRange(today: DateOnlyString): { from: DateOnlyString; to: DateOnlyString } {
  return { from: addDays(today, -(DEFAULT_RANGE_DAYS - 1)), to: today };
}

function defaultQuery(today: DateOnlyString): AttendanceHistoryQuery {
  return {
    ...defaultRange(today),
    employeeId: null,
    status: null,
    sortBy: 'attendanceDate',
    sortDirection: 'desc',
    page: 1,
    pageSize: PAGE_SIZES[0],
  };
}

function toOption(employee: EmployeeListItem): EmployeeOption {
  return { id: employee.id, label: `${employee.fullName} (${employee.employeeNumber})` };
}

function compact(date: string): string {
  return date.replaceAll('-', '');
}
