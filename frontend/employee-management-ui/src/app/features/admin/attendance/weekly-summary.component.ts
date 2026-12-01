import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTableModule } from '@angular/material/table';
import { RouterLink } from '@angular/router';
import { debounceTime, distinctUntilChanged, map } from 'rxjs';

import { inlineErrors } from '../../../core/http/http-context.tokens';
import { EmployeeWeeklySummary } from '../../../core/models/api.models';
import { BreakpointService } from '../../../core/services/breakpoint.service';
import { DemoClockService } from '../../../core/services/demo-clock.service';
import { DurationPipe } from '../../../shared/pipes/duration.pipe';
import { EmptyStateComponent } from '../../../shared/ui/empty-state.component';
import { ErrorPanelComponent } from '../../../shared/ui/error-panel.component';
import { SkeletonComponent } from '../../../shared/ui/skeleton.component';
import { addDays, parseDateOnly, toDateOnly } from '../../../shared/utils/date-only';
import { createLoader } from '../../../shared/utils/loader';
import { AttendanceAdminApi, WeeklySummaryQuery } from '../data/attendance-admin.api';

const PAGE_SIZES = [10, 25, 50, 100];

/**
 * Weekly totals per employee (spec §4.1: "review weekly attendance totals"; PLAN §7.4). The server works out the
 * week (Monday–Sunday, D-05) from any date in it; no date = the current business week.
 */
@Component({
  selector: 'app-weekly-summary',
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
    MatTableModule,
    DurationPipe,
    EmptyStateComponent,
    ErrorPanelComponent,
    SkeletonComponent,
  ],
  templateUrl: './weekly-summary.component.html',
  styleUrl: './attendance-views.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WeeklySummaryComponent {
  private readonly api = inject(AttendanceAdminApi);
  private readonly demoClock = inject(DemoClockService);
  protected readonly breakpoints = inject(BreakpointService);

  protected readonly pageSizes = PAGE_SIZES;
  protected readonly columns = ['employee', 'total', 'daysPresent', 'late', 'missing'];

  protected readonly weekDate = new FormControl<Date | null>(null);
  protected readonly search = new FormControl('', { nonNullable: true });
  protected readonly query = signal<WeeklySummaryQuery>({ page: 1, pageSize: PAGE_SIZES[0] });
  protected readonly summary = createLoader(this.query, (query) => this.api.weeklySummary(query, inlineErrors()));
  protected readonly weekLabel = computed(() => {
    const date = this.query().weekStart;
    return date ? `Week containing ${date}` : 'This week';
  });

  constructor() {
    this.weekDate.valueChanges.pipe(takeUntilDestroyed()).subscribe((value) => {
      if (value === null || !Number.isNaN(value.getTime())) {
        this.update({ weekStart: value ? toDateOnly(value) : null });
      }
    });

    this.search.valueChanges
      .pipe(
        map((value) => value.trim()),
        debounceTime(300),
        distinctUntilChanged(),
        takeUntilDestroyed(),
      )
      .subscribe((search) => this.update({ search: search || null }));
  }

  /** Moves a whole week back or forward from the selected date (or the server's business today). */
  protected shiftWeek(weeks: number): void {
    const base = this.query().weekStart ?? toDateOnly(this.demoClock.businessToday());
    this.weekDate.setValue(parseDateOnly(addDays(base, weeks * 7)));
  }

  protected thisWeek(): void {
    this.weekDate.setValue(null);
  }

  protected onPage(event: PageEvent): void {
    this.query.update((query) => ({ ...query, page: event.pageIndex + 1, pageSize: event.pageSize }));
  }

  protected readonly trackRow = (_index: number, row: EmployeeWeeklySummary): string => row.employeeId;

  private update(changes: Partial<WeeklySummaryQuery>): void {
    this.query.update((query) => ({ ...query, ...changes, page: 1 }));
  }
}
