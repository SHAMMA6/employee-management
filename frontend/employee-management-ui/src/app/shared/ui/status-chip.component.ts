import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';

type ChipTone = 'success' | 'warning' | 'danger' | 'neutral' | 'info';

interface ChipStyle {
  label: string;
  icon: string;
  tone: ChipTone;
}

/** Known statuses → label, icon and colour. Colour is never the only cue: every chip has text and an icon. */
const STATUS_STYLES: Record<string, ChipStyle> = {
  Present: { label: 'On time', icon: 'check_circle', tone: 'success' },
  Late: { label: 'Late', icon: 'schedule', tone: 'warning' },
  Absent: { label: 'Absent', icon: 'cancel', tone: 'danger' },
  NotCheckedIn: { label: 'Not checked in', icon: 'pending', tone: 'neutral' },
  Off: { label: 'Day off', icon: 'weekend', tone: 'neutral' },
  Upcoming: { label: 'Upcoming', icon: 'event', tone: 'neutral' },
  MissingCheckOut: { label: 'Missing check-out', icon: 'warning', tone: 'danger' },
  Corrected: { label: 'Corrected', icon: 'edit_note', tone: 'info' },
  Active: { label: 'Active', icon: 'check_circle', tone: 'success' },
  Inactive: { label: 'Inactive', icon: 'block', tone: 'neutral' },
  Signed: { label: 'Signature on file', icon: 'draw', tone: 'info' },
  Unsigned: { label: 'No signature', icon: 'ink_eraser', tone: 'warning' },
  Admin: { label: 'Admin', icon: 'shield_person', tone: 'info' },
  Employee: { label: 'Employee', icon: 'badge', tone: 'neutral' },
};

/** Compact, read-only status pill (attendance statuses, active/inactive, signature, role). */
@Component({
  selector: 'app-status-chip',
  imports: [MatIconModule],
  template: `
    <mat-icon aria-hidden="true">{{ style().icon }}</mat-icon>
    <span>{{ label() ?? style().label }}</span>
  `,
  host: { '[class]': '"tone-" + style().tone' },
  styles: `
    :host {
      --chip-fg: var(--mat-sys-on-surface-variant);
      --chip-bg: var(--app-neutral-container);
      display: inline-flex;
      align-items: center;
      gap: 4px;
      padding: 2px 10px 2px 6px;
      border-radius: 999px;
      background: var(--chip-bg);
      color: var(--chip-fg);
      font: var(--mat-sys-label-medium);
      white-space: nowrap;
      vertical-align: middle;
    }
    :host(.tone-success) {
      --chip-fg: var(--app-success-text);
      --chip-bg: var(--app-success-container);
    }
    :host(.tone-warning) {
      --chip-fg: var(--app-warning-text);
      --chip-bg: var(--app-warning-container);
    }
    :host(.tone-danger) {
      --chip-fg: var(--app-danger);
      --chip-bg: var(--app-danger-container);
    }
    :host(.tone-info) {
      --chip-fg: var(--mat-sys-on-primary-container);
      --chip-bg: var(--mat-sys-primary-container);
    }
    mat-icon {
      width: 16px;
      height: 16px;
      font-size: 16px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StatusChipComponent {
  readonly status = input.required<string>();
  /** Overrides the default label. */
  readonly label = input<string | null>(null);

  protected readonly style = computed<ChipStyle>(
    () => STATUS_STYLES[this.status()] ?? { label: this.status(), icon: 'label', tone: 'neutral' },
  );
}
