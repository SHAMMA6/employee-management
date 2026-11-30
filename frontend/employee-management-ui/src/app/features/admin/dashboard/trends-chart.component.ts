import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import {
  BarController,
  BarElement,
  CategoryScale,
  ChartConfiguration,
  ChartType,
  Legend,
  LinearScale,
  LineController,
  LineElement,
  PointElement,
  Tooltip,
} from 'chart.js';
import { BaseChartDirective, provideCharts } from 'ng2-charts';

import { DashboardTrendPoint } from '../../../core/models/api.models';
import { ThemeService } from '../../../core/services/theme.service';
import { parseDateOnly } from '../../../shared/utils/date-only';

interface ChartColors {
  primary: string;
  warning: string;
  tertiary: string;
  text: string;
  grid: string;
}

/**
 * Six-week attendance trend (spec §4.1 "attendance trends"; PLAN §9.4): attendance and late arrivals as bars, total
 * worked hours as a line on a second axis. Only the Chart.js parts in use are registered, and the chart lives in the
 * lazy dashboard chunk. A visually hidden table gives screen readers the same numbers.
 */
@Component({
  selector: 'app-trends-chart',
  imports: [BaseChartDirective],
  providers: [
    provideCharts({
      registerables: [
        BarController,
        BarElement,
        LineController,
        LineElement,
        PointElement,
        CategoryScale,
        LinearScale,
        Legend,
        Tooltip,
      ],
    }),
  ],
  template: `
    <div class="chart" role="img" [attr.aria-label]="summary()">
      <canvas baseChart [type]="type" [data]="data()" [options]="options()"></canvas>
    </div>
    <table class="visually-hidden">
      <caption>
        Attendance per week
      </caption>
      <thead>
        <tr>
          <th scope="col">Week of</th>
          <th scope="col">Attendance records</th>
          <th scope="col">Late arrivals</th>
          <th scope="col">Worked hours</th>
        </tr>
      </thead>
      <tbody>
        @for (point of trend(); track point.weekStart) {
          <tr>
            <th scope="row">{{ point.weekStart }}</th>
            <td>{{ point.attendanceCount }}</td>
            <td>{{ point.lateCount }}</td>
            <td>{{ point.totalWorkedHours }}</td>
          </tr>
        }
      </tbody>
    </table>
  `,
  styles: `
    :host {
      display: block;
    }
    .chart {
      position: relative;
      height: 280px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TrendsChartComponent {
  private readonly document = inject(DOCUMENT);
  private readonly theme = inject(ThemeService);

  readonly trend = input.required<DashboardTrendPoint[]>();

  protected readonly type: ChartType = 'bar';

  private readonly colors = computed<ChartColors>(() => {
    this.theme.mode(); // re-read the tokens when the theme changes
    return {
      primary: this.resolve('--mat-sys-primary'),
      warning: this.resolve('--app-warning'),
      tertiary: this.resolve('--mat-sys-tertiary'),
      text: this.resolve('--mat-sys-on-surface-variant'),
      grid: this.resolve('--mat-sys-outline-variant'),
    };
  });

  protected readonly summary = computed(() => {
    const points = this.trend();
    const last = points.at(-1);
    return last
      ? `Attendance trend for the last ${points.length} weeks. Week of ${last.weekStart}: ` +
          `${last.attendanceCount} attendance records, ${last.lateCount} late arrivals, ${last.totalWorkedHours} worked hours.`
      : 'No attendance trend data.';
  });

  protected readonly data = computed<ChartConfiguration['data']>(() => {
    const points = this.trend();
    const colors = this.colors();
    return {
      labels: points.map((point) => weekLabel(point.weekStart)),
      datasets: [
        {
          type: 'bar',
          label: 'Attendance records',
          data: points.map((point) => point.attendanceCount),
          backgroundColor: colors.primary,
          borderRadius: 6,
          yAxisID: 'y',
          order: 2,
        },
        {
          type: 'bar',
          label: 'Late arrivals',
          data: points.map((point) => point.lateCount),
          backgroundColor: colors.warning,
          borderRadius: 6,
          yAxisID: 'y',
          order: 2,
        },
        {
          type: 'line',
          label: 'Worked hours',
          data: points.map((point) => point.totalWorkedHours),
          borderColor: colors.tertiary,
          backgroundColor: colors.tertiary,
          pointRadius: 4,
          tension: 0.3,
          yAxisID: 'hours',
          order: 1,
        },
      ],
    };
  });

  protected readonly options = computed<ChartConfiguration['options']>(() => {
    const colors = this.colors();
    const reducedMotion = this.document.defaultView?.matchMedia?.('(prefers-reduced-motion: reduce)').matches;
    return {
      responsive: true,
      maintainAspectRatio: false,
      animation: reducedMotion ? false : undefined,
      interaction: { mode: 'index', intersect: false },
      plugins: {
        legend: { position: 'bottom', labels: { color: colors.text, usePointStyle: true } },
      },
      scales: {
        x: { ticks: { color: colors.text }, grid: { display: false } },
        y: {
          beginAtZero: true,
          ticks: { color: colors.text, precision: 0 },
          grid: { color: colors.grid },
          title: { display: true, text: 'Records', color: colors.text },
        },
        hours: {
          position: 'right',
          beginAtZero: true,
          ticks: { color: colors.text },
          grid: { display: false },
          title: { display: true, text: 'Hours', color: colors.text },
        },
      },
    };
  });

  /** Resolves a CSS colour token (including light-dark()) to a concrete colour Chart.js can paint. */
  private resolve(token: string): string {
    const view = this.document.defaultView;
    const probe = this.document.createElement('span');
    probe.style.color = `var(${token})`;
    probe.style.display = 'none';
    this.document.body.appendChild(probe);
    const color = view?.getComputedStyle(probe).color || '#052d49';
    probe.remove();
    return color;
  }
}

function weekLabel(weekStart: string): string {
  const date = parseDateOnly(weekStart);
  return date ? date.toLocaleDateString(undefined, { month: 'short', day: 'numeric' }) : weekStart;
}
