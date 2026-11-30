import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';

/** Error state for a data view, with a Retry button (PLAN §9.5: error-with-retry on every data view). */
@Component({
  selector: 'app-error-panel',
  imports: [MatButtonModule, MatIconModule],
  template: `
    <mat-icon class="icon" aria-hidden="true">error</mat-icon>
    <div class="text">
      <p class="title">{{ title() }}</p>
      <p class="message">{{ message() }}</p>
    </div>
    @if (retryable()) {
      <button mat-stroked-button type="button" (click)="retry.emit()">
        <mat-icon aria-hidden="true">refresh</mat-icon>
        Retry
      </button>
    }
  `,
  host: { role: 'alert' },
  styles: `
    :host {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 12px 16px;
      padding: 16px;
      border-radius: 12px;
      border-left: 4px solid var(--app-danger);
      background: var(--app-danger-container);
      color: var(--mat-sys-on-surface);
    }
    .icon {
      color: var(--app-danger);
    }
    .text {
      flex: 1 1 220px;
    }
    .title {
      margin: 0;
      font: var(--mat-sys-title-small);
    }
    .message {
      margin: 2px 0 0;
      font: var(--mat-sys-body-medium);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ErrorPanelComponent {
  readonly title = input("Couldn't load this data");
  readonly message = input.required<string>();
  readonly retryable = input(true);
  readonly retry = output<void>();
}
