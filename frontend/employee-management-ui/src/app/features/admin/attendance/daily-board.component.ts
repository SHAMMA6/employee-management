import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { RouterLink } from '@angular/router';
import { debounceTime, distinctUntilChanged, map } from 'rxjs';

import { inlineErrors } from '../../../core/http/http-context.tokens';
import { DailyAttendanceRow, DailyBoardStatus } from '../../../core/models/api.models';
import { BreakpointService } from '../../../core/services/breakpoint.service';
import { DemoClockService } from '../../../core/services/demo-clock.service';
import { DurationPipe } from '../../../shared/pipes/duration.pipe';
import { EmptyStateComponent } from '../../../shared/ui/empty-state.component';
import { ErrorPanelComponent } from '../../../shared/ui/error-panel.component';
import { SkeletonComponent } from '../../../shared/ui/skeleton.component';
import { StatusChipComponent } from '../../../shared/ui/status-chip.component';
import { toDateOnly } from '../../../shared/utils/date-only';
import { createLoader } from '../../../shared/utils/loader';
import { AttendanceAdminApi, DailyBoardQuery } from '../data/attendance-admin.api';

const PAGE_SIZES = [10, 25, 50, 100];

export const DAILY_STATUSES: { value: DailyBoardStatus; label: string }[] = [
  { value: 'Present', label: 'On time' },
  { value: 'Late', label: 'Late' },
  { value: 'NotCheckedIn', label: 'Not checked in' },
  { value: 'Absent', label: 'Absent' },
  { value: 'Off', label: 'Day off' },
];

/**
 * Daily board (spec §4.1: "view daily attendance and filter by date, employee, or status"; PLAN §7.5): every active
 * employee with that day's status, computed by the server. No date = the server's business today.
 */
@Component({
  selector: 'app-daily-board',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    MatButtonModule,
    MatDatepickerModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatPaginatorModule,
    MatProgressBarModule,
    MatSelectModule,
    MatTableModule,
    DurationPipe,
    EmptyStateComponent,
    ErrorPanelComponent,
    SkeletonComponent,
    StatusChipComponent,
  ],
  templateUrl: './daily-board.component.html',
  styleUrl: './attendance-views.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DailyBoardComponent {
  private readonly api = inject(AttendanceAdminApi);
  private readonly demoClock = inject(DemoClockService);
  protected readonly breakpoints = inject(BreakpointService);

  protected readonly statuses = DAILY_STATUSES;
  protected readonly pageSizes = PAGE_SIZES;
  protected readonly columns = ['employee', 'status', 'checkIn', 'checkOut', 'worked'];
  /** The picker stops at the server's business today (it follows the demo clock); the server rejects future dates. */
  protected readonly maxDate = computed(() => this.demoClock.businessToday());

  protected readonly date = new FormControl<Date | null>(null);
  protected readonly search = new FormControl('', { nonNullable: true });
  protected readonly query = signal<DailyBoardQuery>({ page: 1, pageSize: PAGE_SIZES[0] });
  protected readonly board = createLoader(this.query, (query) => this.api.daily(query, inlineErrors()));
  protected readonly hasFilters = computed(() => {
    const query = this.query();
    return !!query.date || !!query.status || !!query.search;
  });

  constructor() {
    this.search.valueChanges
      .pipe(
        map((value) => value.trim()),
        debounceTime(300),
        distinctUntilChanged(),
        takeUntilDestroyed(),
      )
      .subscribe((search) => this.update({ search: search || null }));

    this.date.valueChanges.pipe(takeUntilDestroyed()).subscribe((value) => {
      if (value === null || !Number.isNaN(value.getTime())) {
        this.update({ date: value ? toDateOnly(value) : null });
      }
    });

    effect(() => {
      if (this.demoClock.changes() > 0) {
        untracked(() => this.board.reload());
      }
    });
  }

  protected onStatus(status: DailyBoardStatus | null): void {
    this.update({ status });
  }

  protected onPage(event: PageEvent): void {
    this.query.update((query) => ({ ...query, page: event.pageIndex + 1, pageSize: event.pageSize }));
  }

  protected showToday(): void {
    this.date.setValue(null);
  }

  protected clearFilters(): void {
    this.search.setValue('', { emitEvent: false });
    this.date.setValue(null, { emitEvent: false });
    this.query.update((query) => ({ page: 1, pageSize: query.pageSize }));
  }

  protected readonly trackRow = (_index: number, row: DailyAttendanceRow): string => row.employeeId;

  private update(changes: Partial<DailyBoardQuery>): void {
    this.query.update((query) => ({ ...query, ...changes, page: 1 }));
  }
}
