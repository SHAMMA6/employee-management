import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { tap } from 'rxjs';

import { inlineErrors } from '../../../core/http/http-context.tokens';
import { DateOnlyString } from '../../../core/models/api.models';
import { BreakpointService } from '../../../core/services/breakpoint.service';
import { DurationPipe } from '../../../shared/pipes/duration.pipe';
import { ErrorPanelComponent } from '../../../shared/ui/error-panel.component';
import { PageHeaderComponent } from '../../../shared/ui/page-header.component';
import { SkeletonComponent } from '../../../shared/ui/skeleton.component';
import { StatusChipComponent } from '../../../shared/ui/status-chip.component';
import { addDays, parseDateOnly } from '../../../shared/utils/date-only';
import { createLoader } from '../../../shared/utils/loader';
import { MeApi } from '../data/me.api';
import { WeekProgressComponent } from '../shared/week-progress.component';

/**
 * My attendance (spec §4.2: current-week attendance, weekly history and total weekly hours; PLAN §9.4): a week
 * navigator over the server's weekly summary. The first load (no date) is the current business week, which also
 * bounds "Next", so the browser's clock is never needed.
 */
@Component({
  selector: 'app-my-attendance',
  imports: [
    MatButtonModule,
    MatIconModule,
    MatProgressBarModule,
    DurationPipe,
    ErrorPanelComponent,
    PageHeaderComponent,
    SkeletonComponent,
    StatusChipComponent,
    WeekProgressComponent,
  ],
  templateUrl: './my-attendance.component.html',
  styleUrl: './my-attendance.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MyAttendanceComponent {
  private readonly api = inject(MeApi);
  protected readonly breakpoints = inject(BreakpointService);

  /** null = the current week. */
  protected readonly weekStart = signal<DateOnlyString | null>(null);
  private readonly currentWeekStart = signal<DateOnlyString | null>(null);

  protected readonly week = createLoader(this.weekStart, (weekStart) =>
    this.api.weeklySummary(weekStart, inlineErrors()).pipe(
      tap((summary) => {
        if (weekStart === null) {
          this.currentWeekStart.set(summary.weekStart);
        }
      }),
    ),
  );

  protected readonly isCurrentWeek = computed(() => {
    const shown = this.week.value()?.weekStart;
    return this.weekStart() === null || (!!shown && shown === this.currentWeekStart());
  });
  protected readonly rangeLabel = computed(() => {
    const week = this.week.value();
    return week ? `${formatDay(week.weekStart, false)} – ${formatDay(week.weekEnd, true)}` : '';
  });

  protected previousWeek(): void {
    const shown = this.week.value()?.weekStart;
    if (shown) {
      this.weekStart.set(addDays(shown, -7));
    }
  }

  protected nextWeek(): void {
    const shown = this.week.value()?.weekStart;
    if (!shown || this.isCurrentWeek()) {
      return;
    }
    const next = addDays(shown, 7);
    this.weekStart.set(next === this.currentWeekStart() ? null : next);
  }

  protected thisWeek(): void {
    this.weekStart.set(null);
  }

  protected dayLabel(date: string): string {
    return formatDay(date, false);
  }
}

function formatDay(value: string, withYear: boolean): string {
  const date = parseDateOnly(value);
  return date
    ? date.toLocaleDateString(undefined, { day: 'numeric', month: 'short', ...(withYear ? { year: 'numeric' } : {}) })
    : value;
}
