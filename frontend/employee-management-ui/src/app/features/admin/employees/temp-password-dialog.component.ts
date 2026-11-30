import { Clipboard } from '@angular/cdk/clipboard';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialog, MatDialogModule } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';
import { Observable } from 'rxjs';

export interface TempPasswordDialogData {
  employeeName: string;
  userName: string;
  email: string;
  temporaryPassword: string;
  reason: 'created' | 'reset';
}

/**
 * Shows a temporary password exactly once (PLAN D-08): the API returns it a single time and never stores it in
 * plain text. The dialog can only be closed with the explicit button, so it is not dismissed by accident.
 */
@Component({
  selector: 'app-temp-password-dialog',
  imports: [MatDialogModule, MatButtonModule, MatIconModule, MatTooltipModule],
  template: `
    <h2 mat-dialog-title class="title">
      <mat-icon aria-hidden="true">key</mat-icon>
      {{ data.reason === 'created' ? 'Employee created' : 'Password reset' }}
    </h2>
    <mat-dialog-content>
      <p class="intro">
        Give these sign-in details to <strong>{{ data.employeeName }}</strong> through a secure channel.
        {{ data.reason === 'reset' ? 'Their old password and sessions no longer work.' : '' }}
      </p>
      <dl class="credentials">
        <dt>Username</dt>
        <dd>
          <code>{{ data.userName }}</code> <span class="or">or {{ data.email }}</span>
        </dd>
        <dt>Temporary password</dt>
        <dd class="password-row">
          <code class="password" data-testid="temp-password">{{ data.temporaryPassword }}</code>
          <button
            mat-icon-button
            type="button"
            (click)="copy()"
            [matTooltip]="copied() ? 'Copied' : 'Copy password'"
            [attr.aria-label]="copied() ? 'Password copied' : 'Copy password'"
          >
            <mat-icon>{{ copied() ? 'check' : 'content_copy' }}</mat-icon>
          </button>
        </dd>
      </dl>
      <p class="warning" role="note">
        <mat-icon aria-hidden="true">warning</mat-icon>
        This password is shown only once. The employee must change it when they first sign in.
      </p>
      <p class="visually-hidden" aria-live="polite">{{ copied() ? 'Password copied to the clipboard.' : '' }}</p>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-flat-button type="button" [mat-dialog-close]="true" cdkFocusInitial>Done</button>
    </mat-dialog-actions>
  `,
  styles: `
    .title {
      display: flex;
      align-items: center;
      gap: 8px;
    }
    .intro {
      margin-top: 0;
    }
    .credentials {
      display: grid;
      gap: 4px 0;
      margin: 0 0 16px;
    }
    dt {
      font: var(--mat-sys-label-large);
      color: var(--mat-sys-on-surface-variant);
    }
    dd {
      margin: 0 0 8px;
    }
    .password-row {
      display: flex;
      align-items: center;
      gap: 4px;
    }
    code {
      font-family: 'Roboto Mono', Consolas, monospace;
    }
    .password {
      padding: 6px 10px;
      border-radius: 8px;
      background: var(--mat-sys-surface-container-high);
      font-size: 1.1rem;
      letter-spacing: 0.04em;
      user-select: all;
      word-break: break-all;
    }
    .or {
      color: var(--mat-sys-on-surface-variant);
    }
    .warning {
      display: flex;
      gap: 8px;
      margin: 0;
      padding: 12px;
      border-radius: 8px;
      background: var(--app-warning-container);
      color: var(--mat-sys-on-surface);
    }
    .warning mat-icon {
      flex: none;
      color: var(--app-warning);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TempPasswordDialogComponent {
  protected readonly data = inject<TempPasswordDialogData>(MAT_DIALOG_DATA);
  private readonly clipboard = inject(Clipboard);
  protected readonly copied = signal(false);

  protected copy(): void {
    this.copied.set(this.clipboard.copy(this.data.temporaryPassword));
  }
}

/** Opens the dialog; completes when the admin presses Done. */
export function openTempPasswordDialog(dialog: MatDialog, data: TempPasswordDialogData): Observable<unknown> {
  return dialog
    .open(TempPasswordDialogComponent, {
      data,
      width: '480px',
      maxWidth: 'calc(100vw - 32px)',
      disableClose: true,
      restoreFocus: true,
    })
    .afterClosed();
}
