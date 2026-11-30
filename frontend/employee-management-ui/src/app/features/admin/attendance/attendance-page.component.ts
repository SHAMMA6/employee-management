import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatTabsModule } from '@angular/material/tabs';
import { ActivatedRoute, Router } from '@angular/router';
import { map } from 'rxjs';

import { PageHeaderComponent } from '../../../shared/ui/page-header.component';
import { AttendanceHistoryComponent } from './attendance-history.component';
import { DailyBoardComponent } from './daily-board.component';
import { WeeklySummaryComponent } from './weekly-summary.component';

const TABS = ['today', 'history', 'weekly'] as const;
type AttendanceTab = (typeof TABS)[number];

/**
 * Admin attendance (spec §4.1 attendance management; PLAN §9.4): the daily board, the history with export and
 * corrections, and weekly totals. The selected tab is in the URL (?tab=history) so it survives reloads and links.
 */
@Component({
  selector: 'app-attendance-page',
  imports: [
    MatTabsModule,
    PageHeaderComponent,
    AttendanceHistoryComponent,
    DailyBoardComponent,
    WeeklySummaryComponent,
  ],
  template: `
    <section class="page">
      <app-page-header
        title="Attendance"
        subtitle="Daily board, full history with export and corrections, and weekly totals."
      />
      <mat-tab-group
        [selectedIndex]="selectedIndex()"
        (selectedIndexChange)="select($event)"
        mat-stretch-tabs="false"
        mat-align-tabs="start"
        animationDuration="0ms"
      >
        <mat-tab label="Daily board">
          <ng-template matTabContent><app-daily-board /></ng-template>
        </mat-tab>
        <mat-tab label="History & export">
          <ng-template matTabContent>
            <app-attendance-history [initialEmployeeId]="employeeId()" [initialEmployeeName]="employeeName()" />
          </ng-template>
        </mat-tab>
        <mat-tab label="Weekly summary">
          <ng-template matTabContent><app-weekly-summary /></ng-template>
        </mat-tab>
      </mat-tab-group>
    </section>
  `,
  styles: `
    mat-tab-group {
      --mat-tab-header-divider-color: var(--mat-sys-outline-variant);
    }
    :host ::ng-deep .mat-mdc-tab-body-content {
      padding-top: 16px;
      overflow: visible;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AttendancePageComponent {
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  private readonly params = toSignal(this.route.queryParamMap, { initialValue: this.route.snapshot.queryParamMap });
  protected readonly selectedIndex = computed(() => {
    const index = TABS.indexOf(this.params().get('tab') as AttendanceTab);
    return index >= 0 ? index : 0;
  });
  protected readonly employeeId = toSignal(this.route.queryParamMap.pipe(map((p) => p.get('employeeId'))), {
    initialValue: this.route.snapshot.queryParamMap.get('employeeId'),
  });
  protected readonly employeeName = toSignal(this.route.queryParamMap.pipe(map((p) => p.get('employeeName'))), {
    initialValue: this.route.snapshot.queryParamMap.get('employeeName'),
  });

  protected select(index: number): void {
    if (index === this.selectedIndex()) {
      return;
    }
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { tab: index === 0 ? null : TABS[index] },
      replaceUrl: true,
    });
  }
}
