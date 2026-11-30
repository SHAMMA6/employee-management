import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Router, RouterLink } from '@angular/router';

import { AuthService } from '../../../core/auth/auth.service';
import { problemMessage } from '../../../core/models/problem-details';
import { NotificationService } from '../../../core/services/notification.service';
import { applyServerErrors } from '../../../shared/utils/apply-server-errors';
import {
  matchingPasswordsValidator,
  PASSWORD_RULES,
  passwordPolicyValidator,
} from '../../../shared/utils/password-policy';

/**
 * Change password. Forced after an admin-issued temporary password (every other screen redirects here until it is
 * done), or voluntary from the user menu. Success starts a new session and signs out the user's other sessions.
 */
@Component({
  selector: 'app-change-password',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    MatFormFieldModule,
    MatInputModule,
    MatButtonModule,
    MatIconModule,
    MatProgressSpinnerModule,
  ],
  templateUrl: './change-password.component.html',
  styleUrl: './change-password.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ChangePasswordComponent {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly notifications = inject(NotificationService);

  protected readonly forced = this.auth.mustChangePassword;
  protected readonly user = this.auth.user;
  protected readonly rules = PASSWORD_RULES;
  protected readonly submitting = signal(false);
  protected readonly formError = signal<string | null>(null);
  protected readonly hide = signal(true);

  protected readonly form = inject(NonNullableFormBuilder).group(
    {
      currentPassword: ['', [Validators.required]],
      newPassword: ['', [Validators.required, passwordPolicyValidator]],
      confirmPassword: ['', [Validators.required]],
    },
    { validators: matchingPasswordsValidator('newPassword', 'confirmPassword') },
  );

  private readonly newPassword = toSignal(this.form.controls.newPassword.valueChanges, { initialValue: '' });

  protected readonly ruleStates = computed(() => {
    const value = this.newPassword();
    return this.rules.map((rule) => ({ label: rule.label, met: rule.test(value) }));
  });

  protected submit(): void {
    if (this.form.invalid || this.submitting()) {
      this.form.markAllAsTouched();
      return;
    }
    const { currentPassword, newPassword } = this.form.getRawValue();
    this.submitting.set(true);
    this.formError.set(null);

    this.auth.changePassword({ currentPassword, newPassword }).subscribe({
      next: () => {
        this.notifications.success('Your password was changed.');
        void this.router.navigateByUrl(this.auth.homeUrl());
      },
      error: (error: unknown) => {
        this.submitting.set(false);
        const unmatched = applyServerErrors(this.form, error);
        const hasFieldErrors = Object.values(this.form.controls).some((control) => control.hasError('server'));
        this.formError.set(unmatched[0] ?? (hasFieldErrors ? null : problemMessage(error)));
      },
    });
  }

  protected signOut(): void {
    void this.auth.logout();
  }
}
