import { ChangeDetectionStrategy, Component, computed, inject, output } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { interval, map, startWith } from 'rxjs';

import { currentServerLocalTime, DemoClockService } from '../services/demo-clock.service';

/** App-wide notice while the server runs on simulated time: "Demo clock active — simulated 08:00 (Asia/Dubai)". */
@Component({
  selector: 'app-demo-clock-banner',
  imports: [MatButtonModule, MatIconModule],
  template: `
    @if (display(); as clock) {
      <div class="banner" role="status">
        <mat-icon aria-hidden="true">more_time</mat-icon>
        <span class="text">
          <strong>Demo clock active</strong> — simulated {{ clock.time }} on {{ clock.date }} ({{ clock.zone }})
        </span>
        @if (clockService.toolsAvailable()) {
          <button mat-button type="button" (click)="openTools.emit()">Change</button>
        }
      </div>
    }
  `,
  styles: `
    .banner {
      display: flex;
      align-items: center;
      gap: 4px 12px;
      padding: 6px var(--app-gutter);
      background: var(--app-warning-container);
      color: var(--mat-sys-on-surface);
      border-bottom: 1px solid var(--mat-sys-outline-variant);
      font: var(--mat-sys-body-medium);
    }
    mat-icon {
      color: var(--app-warning);
      flex: none;
    }
    .text {
      flex: 1 1 0;
      min-width: 0;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DemoClockBannerComponent {
  protected readonly clockService = inject(DemoClockService);
  readonly openTools = output<void>();

  // The simulated time keeps running on the server; advance the displayed value from the last reading.
  private readonly nowMs = toSignal(
    interval(10_000).pipe(
      startWith(0),
      map(() => Date.now()),
    ),
    { initialValue: Date.now() },
  );

  protected readonly display = computed(() => {
    const state = this.clockService.state();
    if (!state?.isActive) {
      return null;
    }
    const { date, time } = currentServerLocalTime(state, this.nowMs());
    return { date, time, zone: state.timeZoneId };
  });
}
