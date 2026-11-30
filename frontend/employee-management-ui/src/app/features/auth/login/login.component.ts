import { HttpErrorResponse, HttpStatusCode } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, input, signal, viewChild } from '@angular/core';
import { FormGroupDirective, NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Router } from '@angular/router';

import { AuthService } from '../../../core/auth/auth.service';
import { safeReturnUrl } from '../../../core/guards/auth.guards';
import { problemCode, problemMessage } from '../../../core/models/problem-details';

/**
 * Sign-in with an employee number, "admin", or an email (PLAN D-08). Server messages are shown verbatim inline:
 * invalid credentials, lockout, the spec's inactive-account message, and rate limiting (with the wait time).
 */
@Component({
  selector: 'app-login',
  imports: [
    ReactiveFormsModule,
    MatFormFieldModule,
    MatInputModule,
    MatButtonModule,
    MatIconModule,
    MatProgressSpinnerModule,
  ],
  templateUrl: './login.component.html',
  styleUrl: './login.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LoginComponent {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  /** Bound from the query string (withComponentInputBinding). */
  readonly returnUrl = input<string | undefined>();

  protected readonly form = inject(NonNullableFormBuilder).group({
    userNameOrEmail: ['', [Validators.required, Validators.maxLength(256)]],
    password: ['', [Validators.required]],
  });

  private readonly formDirective = viewChild.required<FormGroupDirective>('formDirective');

  protected readonly submitting = signal(false);
  protected readonly hidePassword = signal(true);
  protected readonly serverError = signal<{ message: string; code: string | null } | null>(null);

  protected submit(): void {
    if (this.form.invalid || this.submitting()) {
      this.form.markAllAsTouched();
      return;
    }

    const { userNameOrEmail, password } = this.form.getRawValue();
    this.submitting.set(true);
    this.serverError.set(null);

    this.auth.login({ userNameOrEmail: userNameOrEmail.trim(), password }).subscribe({
      next: (user) => {
        const target = user.mustChangePassword
          ? '/change-password'
          : (safeReturnUrl(this.returnUrl()) ?? this.auth.homeUrl());
        void this.router.navigateByUrl(target);
      },
      error: (error: unknown) => {
        this.submitting.set(false);
        // Clear the password without flagging it as a missing required field straight away.
        this.formDirective().resetForm({ userNameOrEmail: this.form.controls.userNameOrEmail.value, password: '' });
        this.serverError.set({ message: loginErrorMessage(error), code: problemCode(error) });
      },
    });
  }
}

/** The message to show for a failed sign-in; rate limiting adds how long to wait (Retry-After, seconds). */
export function loginErrorMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse && error.status === HttpStatusCode.TooManyRequests) {
    const seconds = Number(error.headers.get('Retry-After'));
    const base = problemMessage(error, 'Too many requests. Please wait and try again.');
    return Number.isFinite(seconds) && seconds > 0 ? `${base} You can try again in ${seconds} seconds.` : base;
  }
  return problemMessage(error, 'Sign-in failed. Please try again.');
}
