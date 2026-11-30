import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';

import { SkeletonComponent } from './skeleton.component';

export type StatTone = 'primary' | 'tertiary' | 'success' | 'warning' | 'danger' | 'neutral';

/** KPI tile for dashboards: icon, value, label, optional hint (also exposed as a tooltip, e.g. a formula). */
@Component({
  selector: 'app-stat-card',
  imports: [MatIconModule, MatTooltipModule, SkeletonComponent],
  template: `
    <div class="icon-wrap" aria-hidden="true">
      <mat-icon>{{ icon() }}</mat-icon>
    </div>
    <div class="body">
      @if (loading()) {
        <app-skeleton [lines]="2" height="18px" [label]="'Loading ' + label()" />
      } @else {
        <p class="value">{{ value() }}</p>
        <p class="label">
          {{ label() }}
          @if (hint()) {
            <!-- A real button: focusable, announced with its explanation, and the tooltip opens on focus or hover. -->
            <button type="button" class="hint" [matTooltip]="hint() ?? ''" [attr.aria-label]="hint()">
              <mat-icon aria-hidden="true">info</mat-icon>
            </button>
          }
        </p>
      }
    </div>
  `,
  host: { '[class]': '"tone-" + tone()' },
  styles: `
    :host {
      --tone: var(--mat-sys-primary);
      --tone-container: var(--mat-sys-primary-container);
      display: flex;
      align-items: center;
      gap: 16px;
      padding: 20px;
      border-radius: 16px;
      background: var(--mat-sys-surface-container-low);
      border: 1px solid var(--mat-sys-outline-variant);
    }
    :host(.tone-tertiary) {
      --tone: var(--mat-sys-tertiary);
      --tone-container: var(--mat-sys-tertiary-container);
    }
    :host(.tone-success) {
      --tone: var(--app-success);
      --tone-container: var(--app-success-container);
    }
    :host(.tone-warning) {
      --tone: var(--app-warning);
      --tone-container: var(--app-warning-container);
    }
    :host(.tone-danger) {
      --tone: var(--app-danger);
      --tone-container: var(--app-danger-container);
    }
    :host(.tone-neutral) {
      --tone: var(--mat-sys-on-surface-variant);
      --tone-container: var(--mat-sys-surface-container-highest);
    }
    .icon-wrap {
      display: grid;
      place-items: center;
      flex: none;
      width: 48px;
      height: 48px;
      border-radius: 12px;
      background: var(--tone-container);
      color: var(--tone);
    }
    .body {
      flex: 1;
      min-width: 0;
    }
    .value {
      margin: 0;
      font: var(--mat-sys-headline-medium);
      color: var(--mat-sys-on-surface);
    }
    .label {
      display: flex;
      align-items: center;
      gap: 4px;
      margin: 2px 0 0;
      font: var(--mat-sys-body-medium);
      color: var(--mat-sys-on-surface-variant);
    }
    .hint {
      display: inline-grid;
      place-items: center;
      width: 24px;
      height: 24px;
      padding: 0;
      border: 0;
      border-radius: 50%;
      background: none;
      color: inherit;
      cursor: help;
    }
    .hint mat-icon {
      width: 18px;
      height: 18px;
      font-size: 18px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StatCardComponent {
  readonly label = input.required<string>();
  readonly value = input<string | number | null>(null);
  readonly icon = input('insights');
  readonly tone = input<StatTone>('primary');
  readonly hint = input<string | null>(null);
  readonly loading = input(false);
}
