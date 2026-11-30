import { ChangeDetectionStrategy, Component, inject, Injectable } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialog, MatDialogModule } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { map, Observable } from 'rxjs';

export interface ConfirmDialogData {
  title: string;
  message: string;
  /** Extra lines, e.g. the consequences of a soft delete. */
  details?: string[];
  confirmText?: string;
  cancelText?: string;
  /** 'danger' styles the confirm button as destructive and puts initial focus on Cancel. */
  tone?: 'primary' | 'danger';
  icon?: string;
}

/** Confirmation dialog (spec: delete confirmation). Resolves true only when the user confirms explicitly. */
@Component({
  selector: 'app-confirm-dialog',
  imports: [MatDialogModule, MatButtonModule, MatIconModule],
  template: `
    <h2 mat-dialog-title class="title">
      @if (data.icon) {
        <mat-icon aria-hidden="true" [class.danger]="isDanger">{{ data.icon }}</mat-icon>
      }
      {{ data.title }}
    </h2>
    <mat-dialog-content>
      <p class="message">{{ data.message }}</p>
      @if (data.details?.length) {
        <ul class="details">
          @for (line of data.details; track $index) {
            <li>{{ line }}</li>
          }
        </ul>
      }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" [mat-dialog-close]="false" [attr.cdkFocusInitial]="isDanger ? '' : null">
        {{ data.cancelText ?? 'Cancel' }}
      </button>
      <button
        mat-flat-button
        type="button"
        [class.danger-button]="isDanger"
        [mat-dialog-close]="true"
        [attr.cdkFocusInitial]="isDanger ? null : ''"
      >
        {{ data.confirmText ?? 'Confirm' }}
      </button>
    </mat-dialog-actions>
  `,
  styles: `
    .title {
      display: flex;
      align-items: center;
      gap: 8px;
    }
    .danger {
      color: var(--app-danger);
    }
    .message {
      margin-top: 0;
    }
    .details {
      margin: 0;
      padding-left: 20px;
      color: var(--mat-sys-on-surface-variant);
    }
    .danger-button {
      --mdc-filled-button-container-color: var(--app-danger);
      --mdc-filled-button-label-text-color: #fff;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ConfirmDialogComponent {
  protected readonly data = inject<ConfirmDialogData>(MAT_DIALOG_DATA);
  protected readonly isDanger = this.data.tone === 'danger';
}

/** Opens the confirm dialog; emits true on confirm, false on cancel, Escape or backdrop click. */
@Injectable({ providedIn: 'root' })
export class ConfirmDialogService {
  private readonly dialog = inject(MatDialog);

  confirm(data: ConfirmDialogData): Observable<boolean> {
    return this.dialog
      .open<ConfirmDialogComponent, ConfirmDialogData, boolean>(ConfirmDialogComponent, {
        data,
        width: '440px',
        maxWidth: 'calc(100vw - 32px)',
        role: data.tone === 'danger' ? 'alertdialog' : 'dialog',
        autoFocus: 'first-tabbable',
        restoreFocus: true,
      })
      .afterClosed()
      .pipe(map((result) => result === true));
  }
}
