import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

import { formatDuration } from '../../../shared/pipes/duration.pipe';

const RADIUS = 52;
const CIRCUMFERENCE = 2 * Math.PI * RADIUS;

/** Progress ring: worked time this week against the weekly target (D-05, progress display only). */
@Component({
  selector: 'app-week-progress',
  template: `
    <svg viewBox="0 0 120 120" aria-hidden="true">
      <circle class="track" cx="60" cy="60" [attr.r]="radius" />
      <circle
        class="bar"
        cx="60"
        cy="60"
        [attr.r]="radius"
        [attr.stroke-dasharray]="circumference"
        [attr.stroke-dashoffset]="offset()"
      />
    </svg>
    <div class="center">
      <span class="value">{{ worked() }}</span>
      <span class="target">of {{ target() }}</span>
    </div>
  `,
  host: {
    role: 'progressbar',
    '[attr.aria-valuemin]': '0',
    '[attr.aria-valuemax]': '100',
    '[attr.aria-valuenow]': 'percent()',
    '[attr.aria-valuetext]': 'worked() + " of " + target() + " target"',
    '[attr.aria-label]': '"Worked this week"',
  },
  styles: `
    :host {
      position: relative;
      display: inline-grid;
      place-items: center;
      width: 140px;
      height: 140px;
    }
    svg {
      width: 100%;
      height: 100%;
      transform: rotate(-90deg);
    }
    circle {
      fill: none;
      stroke-width: 12;
    }
    .track {
      stroke: var(--mat-sys-surface-container-highest);
    }
    .bar {
      stroke: var(--mat-sys-primary);
      stroke-linecap: round;
      transition: stroke-dashoffset 0.6s ease;
    }
    .center {
      position: absolute;
      display: flex;
      flex-direction: column;
      align-items: center;
    }
    .value {
      font: var(--mat-sys-title-large);
    }
    .target {
      font: var(--mat-sys-body-small);
      color: var(--mat-sys-on-surface-variant);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WeekProgressComponent {
  readonly workedMinutes = input.required<number>();
  readonly targetMinutes = input.required<number>();

  protected readonly radius = RADIUS;
  protected readonly circumference = CIRCUMFERENCE;
  protected readonly percent = computed(() => {
    const target = this.targetMinutes();
    return target > 0 ? Math.min(100, Math.round((this.workedMinutes() / target) * 100)) : 0;
  });
  protected readonly offset = computed(() => CIRCUMFERENCE * (1 - this.percent() / 100));
  protected readonly worked = computed(() => formatDuration(this.workedMinutes(), '0m'));
  protected readonly target = computed(() => formatDuration(this.targetMinutes(), '0m'));
}
