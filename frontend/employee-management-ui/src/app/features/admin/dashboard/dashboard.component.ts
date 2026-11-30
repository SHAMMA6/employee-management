import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';
import { RouterLink } from '@angular/router';

import { inlineErrors } from '../../../core/http/http-context.tokens';
import { DemoClockService } from '../../../core/services/demo-clock.service';
import { EmptyStateComponent } from '../../../shared/ui/empty-state.component';
import { ErrorPanelComponent } from '../../../shared/ui/error-panel.component';
import { PageHeaderComponent } from '../../../shared/ui/page-header.component';
import { SkeletonComponent } from '../../../shared/ui/skeleton.component';
import { StatCardComponent, StatTone } from '../../../shared/ui/stat-card.component';
import { StatusChipComponent } from '../../../shared/ui/status-chip.component';
import { createLoader } from '../../../shared/utils/loader';
import { AdminReportsApi } from '../data/admin-reports.api';
import { AttendanceAdminApi } from '../data/attendance-admin.api';
import { TrendsChartComponent } from './trends-chart.component';

interface Kpi {
  label: string;
  value: string | number | null;
  icon: string;
  tone: StatTone;
  hint?: string;
}

/** Hint shown on the average-hours card (D-17: the spec does not define the formula, so it is made explicit). */
export const AVERAGE_HOURS_FORMULA =
  'Completed hours this week of active employees ÷ active employees with at least one attendance record this week.';

/**
 * Admin dashboard (spec §4.1; PLAN §7.5, §9.4): the six spec KPIs plus missing check-outs, a six-week trend chart and
 * a snapshot of today's board. All numbers come from the server for the business date in the business time zone.
 */
@Component({
  selector: 'app-dashboard',
  imports: [
    RouterLink,
    MatButtonModule,
    MatIconModule,
    MatTooltipModule,
    EmptyStateComponent,
    ErrorPanelComponent,
    PageHeaderComponent,
    SkeletonComponent,
    StatCardComponent,
    StatusChipComponent,
    TrendsChartComponent,
  ],
  providers: [DecimalPipe],
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DashboardComponent {
  private readonly reports = inject(AdminReportsApi);
  private readonly attendance = inject(AttendanceAdminApi);
  private readonly decimal = inject(DecimalPipe);
  private readonly demoClock = inject(DemoClockService);

  private readonly trigger = signal(0);
  protected readonly summary = createLoader(this.trigger, () => this.reports.dashboard(inlineErrors()));
  protected readonly today = createLoader(this.trigger, () =>
    this.attendance.daily({ page: 1, pageSize: 8 }, inlineErrors()),
  );

  protected readonly kpis = computed<Kpi[]>(() => {
    const s = this.summary.value();
    return [
      { label: 'Active employees', value: s?.totalActiveEmployees ?? null, icon: 'groups', tone: 'primary' },
      { label: 'Checked in today', value: s?.checkedInToday ?? null, icon: 'how_to_reg', tone: 'success' },
      { label: 'Not checked in today', value: s?.notCheckedInToday ?? null, icon: 'person_alert', tone: 'neutral' },
      { label: 'Late arrivals today', value: s?.lateArrivalsToday ?? null, icon: 'schedule', tone: 'warning' },
      {
        label: 'Attendance records this week',
        value: s?.attendanceRecordsThisWeek ?? null,
        icon: 'event_note',
        tone: 'tertiary',
      },
      {
        label: 'Average weekly working hours',
        value: s ? `${this.decimal.transform(s.averageWeeklyWorkedHours, '1.0-1')} h` : null,
        icon: 'avg_time',
        tone: 'primary',
        hint: AVERAGE_HOURS_FORMULA,
      },
      {
        label: 'Missing check-outs (last 7 days)',
        value: s?.missingCheckOutsLast7Days ?? null,
        icon: 'running_with_errors',
        tone: s && s.missingCheckOutsLast7Days > 0 ? 'danger' : 'neutral',
        hint: 'Past days with a check-in but no check-out. They count 0 hours until an admin corrects them.',
      },
    ];
  });

  constructor() {
    // Moving the demo clock changes "today": reload so the numbers match the simulated time.
    effect(() => {
      if (this.demoClock.changes() > 0) {
        untracked(() => this.refresh());
      }
    });
  }

  protected refresh(): void {
    this.trigger.update((count) => count + 1);
  }
}
