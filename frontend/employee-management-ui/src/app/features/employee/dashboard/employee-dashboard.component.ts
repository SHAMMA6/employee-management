import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { RouterLink } from '@angular/router';
import { interval, map, Observable, tap } from 'rxjs';

import { AuthService } from '../../../core/auth/auth.service';
import { backgroundRequest, inlineErrors } from '../../../core/http/http-context.tokens';
import { AttendanceActionResponse, TodayAttendance } from '../../../core/models/api.models';
import { problemMessage } from '../../../core/models/problem-details';
import { DemoClockService } from '../../../core/services/demo-clock.service';
import { DurationPipe } from '../../../shared/pipes/duration.pipe';
import { ErrorPanelComponent } from '../../../shared/ui/error-panel.component';
import { SkeletonComponent } from '../../../shared/ui/skeleton.component';
import { StatusChipComponent } from '../../../shared/ui/status-chip.component';
import { createLoader } from '../../../shared/utils/loader';
import { MeApi } from '../data/me.api';
import { WeekProgressComponent } from '../shared/week-progress.component';
import {
  checkInCardView,
  formatClock,
  greetingFor,
  liveServerTime,
  ServerClockSnapshot,
  windowCountdown,
  windowStateAt,
  workedMinutesNow,
} from './check-in-card';

/** Re-read the server state this often in the background (the clock itself ticks locally every second). */
const RESYNC_MS = 5 * 60 * 1000;

interface ActionResult {
  tone: 'success' | 'error';
  message: string;
}

/**
 * Employee dashboard (spec §4.2; PLAN §9.4, D-29): a live clock synced to the server in the business time zone, the
 * check-in window, check-in/check-out with the server's message shown verbatim, today's status and the week so far.
 */
@Component({
  selector: 'app-employee-dashboard',
  imports: [
    RouterLink,
    MatButtonModule,
    MatIconModule,
    MatProgressSpinnerModule,
    DurationPipe,
    ErrorPanelComponent,
    SkeletonComponent,
    StatusChipComponent,
    WeekProgressComponent,
  ],
  templateUrl: './employee-dashboard.component.html',
  styleUrl: './employee-dashboard.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EmployeeDashboardComponent {
  private readonly api = inject(MeApi);
  private readonly auth = inject(AuthService);
  private readonly demoClock = inject(DemoClockService);

  private readonly trigger = signal(0);
  private readonly snapshot = signal<ServerClockSnapshot | null>(null);
  protected readonly today = createLoader(this.trigger, () =>
    this.api.today(inlineErrors()).pipe(tap((today) => this.remember(today))),
  );
  protected readonly week = createLoader(this.trigger, () => this.api.weeklySummary(null, inlineErrors()));

  private readonly nowMs = toSignal(interval(1000).pipe(map(() => Date.now())), { initialValue: Date.now() });
  protected readonly busy = signal<'check-in' | 'check-out' | null>(null);
  /** Browser timestamp of the last background re-read, for the retry back-off only (never touches the snapshot). */
  private resyncAttemptAtMs = 0;
  /** The business date a rollover reload was last attempted for, so a failing reload is not retried every second. */
  private rolloverAttemptedFor: string | null = null;
  protected readonly result = signal<ActionResult | null>(null);

  protected readonly firstName = computed(() => (this.auth.user()?.displayName ?? '').split(' ')[0]);
  protected readonly live = computed(() => {
    const snapshot = this.snapshot();
    return snapshot ? liveServerTime(snapshot, this.nowMs()) : null;
  });
  protected readonly view = computed(() => {
    const today = this.today.value();
    const live = this.live();
    if (!today) {
      return null;
    }
    const state = live
      ? windowStateAt(live.secondsOfDay, today.checkInWindowStart, today.checkInWindowEnd)
      : today.windowState;
    return checkInCardView(today, state);
  });
  protected readonly countdown = computed(() => {
    const today = this.today.value();
    const live = this.live();
    const view = this.view();
    return today && live && view
      ? windowCountdown(live.secondsOfDay, view.windowState, today.checkInWindowStart, today.checkInWindowEnd)
      : null;
  });
  protected readonly greeting = computed(() => greetingFor(this.live()?.secondsOfDay ?? 9 * 3600));
  protected readonly workedToday = computed(() =>
    workedMinutesNow(this.today.value()?.record ?? null, this.live()?.utcMs ?? Date.now()),
  );
  protected readonly longDate = computed(() => {
    const date = this.live()?.date ?? this.today.value()?.businessDate;
    if (!date) {
      return '';
    }
    const [y, m, d] = date.split('-').map(Number);
    return new Date(y, m - 1, d).toLocaleDateString(undefined, {
      weekday: 'long',
      day: 'numeric',
      month: 'long',
      year: 'numeric',
    });
  });
  protected readonly formatClock = formatClock;

  constructor() {
    // Reload after the admin moves the demo clock, when the business day rolls over, and every few minutes.
    effect(() => {
      if (this.demoClock.changes() > 0) {
        untracked(() => this.refresh());
      }
    });
    effect(() => {
      const live = this.live();
      const today = untracked(() => this.today.value());
      if (
        live &&
        today &&
        live.date !== today.businessDate &&
        live.date !== this.rolloverAttemptedFor &&
        !untracked(() => this.today.loading())
      ) {
        // Once per new business date; if it fails, the error panel's Retry button takes over.
        this.rolloverAttemptedFor = live.date;
        untracked(() => this.refresh());
      }
    });
    effect(() => {
      const snapshot = this.snapshot();
      const now = this.nowMs();
      if (snapshot && now - Math.max(snapshot.receivedAtMs, this.resyncAttemptAtMs) > RESYNC_MS) {
        untracked(() => this.resync());
      }
    });
  }

  protected refresh(): void {
    this.trigger.update((count) => count + 1);
  }

  protected checkIn(): void {
    this.act('check-in', this.api.checkIn());
  }

  protected checkOut(): void {
    this.act('check-out', this.api.checkOut());
  }

  private act(kind: 'check-in' | 'check-out', request: Observable<AttendanceActionResponse>): void {
    if (this.busy()) {
      return;
    }
    this.busy.set(kind);
    this.result.set(null);
    request.subscribe({
      next: (response) => {
        this.busy.set(null);
        // The server's message, verbatim (D-29), e.g. "Checked in successfully at 8:02 AM."
        // Announced once, by the card's aria-live region (no snackbar on top of it).
        this.result.set({ tone: 'success', message: response.message });
        this.refresh();
      },
      error: (error: unknown) => {
        this.busy.set(null);
        // Exact spec messages come from the server: "You have already checked in today.",
        // "Check-in is allowed only between 7:30 AM and 9:00 AM.", "Your account is inactive. …"
        this.result.set({ tone: 'error', message: problemMessage(error) });
      },
    });
  }

  /** Quietly re-reads the server state so the clock never drifts far from the server. */
  private resync(): void {
    this.resyncAttemptAtMs = Date.now();
    this.api.today(backgroundRequest()).subscribe({
      next: (today) => {
        this.remember(today);
        this.today.set(today);
      },
      // Keep ticking from the last good reading; try again in half the usual interval.
      error: () => {
        this.resyncAttemptAtMs = Date.now() - RESYNC_MS / 2;
      },
    });
  }

  private remember(today: TodayAttendance): void {
    this.snapshot.set({
      serverTimeUtc: today.serverTimeUtc,
      serverTimeLocal: today.serverTimeLocal,
      receivedAtMs: Date.now(),
    });
  }
}
