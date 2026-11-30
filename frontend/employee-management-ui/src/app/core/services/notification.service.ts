import { inject, Injectable, Injector } from '@angular/core';
import type { MatSnackBar, MatSnackBarConfig } from '@angular/material/snack-bar';

/**
 * Toasts for success and failure (spec §10: "Toast notifications for successful actions"). The snack-bar module
 * (with its overlay) is loaded on the first toast, which keeps it out of the initial bundle.
 */
@Injectable({ providedIn: 'root' })
export class NotificationService {
  private readonly injector = inject(Injector);
  private snackBar: Promise<MatSnackBar> | null = null;

  success(message: string): void {
    this.open(message, { duration: 4000, panelClass: 'app-toast-success', politeness: 'polite' });
  }

  error(message: string): void {
    this.open(message, { duration: 7000, panelClass: 'app-toast-error', politeness: 'assertive' });
  }

  info(message: string): void {
    this.open(message, { duration: 5000, politeness: 'polite' });
  }

  private open(message: string, config: MatSnackBarConfig): void {
    this.snackBar ??= import('@angular/material/snack-bar').then((m) => this.injector.get(m.MatSnackBar));
    void this.snackBar.then((snackBar) => snackBar.open(message, 'Dismiss', config));
  }
}
