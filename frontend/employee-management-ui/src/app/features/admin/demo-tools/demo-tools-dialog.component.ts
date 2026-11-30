import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Observable } from 'rxjs';

import { DemoClockResponse } from '../../../core/models/api.models';
import { problemMessage } from '../../../core/models/problem-details';
import { currentServerLocalTime, DemoClockService } from '../../../core/services/demo-clock.service';
import { NotificationService } from '../../../core/services/notification.service';
import { applyServerErrors } from '../../../shared/utils/apply-server-errors';

interface Preset {
  time: string;
  label: string;
}

/** Times that show every check-in outcome in the demo (PLAN §15): before, on time, late, boundary, after. */
const PRESETS: Preset[] = [
  { time: '07:29', label: 'Before window' },
  { time: '07:30', label: 'Window opens' },
  { time: '08:00', label: 'On time' },
  { time: '08:45', label: 'Late' },
  { time: '09:00', label: 'Last minute' },
  { time: '09:15', label: 'After window' },
];

/**
 * Admin demo tools (PLAN D-23, Development/Demo only): set or reset the server's simulated business time so the
 * 07:30–09:00 check-in window can be demonstrated at any hour. The server validates everything.
 */
@Component({
  selector: 'app-demo-tools-dialog',
  imports: [
    ReactiveFormsModule,
    MatDialogModule,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatIconModule,
    MatProgressSpinnerModule,
  ],
  templateUrl: './demo-tools-dialog.component.html',
  styleUrl: './demo-tools-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DemoToolsDialogComponent {
  private readonly clock = inject(DemoClockService);
  private readonly notifications = inject(NotificationService);
  private readonly dialogRef = inject(MatDialogRef<DemoToolsDialogComponent>);

  protected readonly presets = PRESETS;
  protected readonly busy = signal(false);
  protected readonly formError = signal<string | null>(null);

  protected readonly current = computed(() => {
    const state = this.clock.state();
    if (!state) {
      return null;
    }
    const { date, time } = currentServerLocalTime(state, Date.now());
    return { date, time, zone: state.timeZoneId, isActive: state.isActive };
  });

  protected readonly form = inject(NonNullableFormBuilder).group({
    time: ['08:00', [Validators.required, Validators.pattern(/^([01]\d|2[0-3]):[0-5]\d(:[0-5]\d)?$/)]],
    date: [''],
  });

  protected usePreset(time: string): void {
    this.form.controls.time.setValue(time);
    this.form.controls.time.markAsTouched();
  }

  protected apply(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const { time, date } = this.form.getRawValue();
    this.run(
      this.clock.set(date ? { time, date } : { time }),
      (response) => `Demo clock set to ${localTime(response)}.`,
    );
  }

  protected resetClock(): void {
    this.run(this.clock.reset(), () => 'Demo clock reset to real time.');
  }

  private run(request: Observable<DemoClockResponse>, success: (response: DemoClockResponse) => string): void {
    this.busy.set(true);
    this.formError.set(null);
    request.subscribe({
      next: (response) => {
        this.notifications.success(success(response));
        this.dialogRef.close(true);
      },
      error: (error: unknown) => {
        this.busy.set(false);
        const unmatched = applyServerErrors(this.form, error);
        this.formError.set(unmatched[0] ?? problemMessage(error));
      },
    });
  }
}

function localTime(response: DemoClockResponse): string {
  return response.simulatedLocalTime.slice(11, 16);
}
