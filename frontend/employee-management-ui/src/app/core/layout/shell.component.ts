import { DOCUMENT } from '@angular/common';
import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  effect,
  ElementRef,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatDividerModule } from '@angular/material/divider';
import { MatIconModule } from '@angular/material/icon';
import { MatListModule } from '@angular/material/list';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSidenavModule } from '@angular/material/sidenav';
import { MatToolbarModule } from '@angular/material/toolbar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter, interval } from 'rxjs';

import { AuthService } from '../auth/auth.service';
import { BreakpointService } from '../services/breakpoint.service';
import { DemoClockService } from '../services/demo-clock.service';
import { LoadingService } from '../services/loading.service';
import { ThemeService } from '../services/theme.service';
import { DemoClockBannerComponent } from './demo-clock-banner.component';
import { navSectionsFor } from './nav-items';

const CLOCK_SYNC_MS = 60_000;

/**
 * Signed-in layout (spec §10): toolbar, role-based side navigation (side on desktop, overlay on smaller screens),
 * global progress bar, demo-clock banner, and the user menu (change password, theme, demo tools, sign out).
 */
@Component({
  selector: 'app-shell',
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    MatToolbarModule,
    MatSidenavModule,
    MatListModule,
    MatIconModule,
    MatButtonModule,
    MatMenuModule,
    MatDividerModule,
    MatTooltipModule,
    MatProgressBarModule,
    DemoClockBannerComponent,
  ],
  templateUrl: './shell.component.html',
  styleUrl: './shell.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ShellComponent {
  protected readonly auth = inject(AuthService);
  protected readonly breakpoints = inject(BreakpointService);
  protected readonly loading = inject(LoadingService);
  protected readonly theme = inject(ThemeService);
  protected readonly demoClock = inject(DemoClockService);
  private readonly dialog = inject(MatDialog);
  private readonly router = inject(Router);
  private readonly document = inject(DOCUMENT);
  private readonly destroyRef = inject(DestroyRef);

  private readonly main = viewChild.required<ElementRef<HTMLElement>>('main');

  protected readonly sections = computed(() => navSectionsFor(this.auth.user()));
  protected readonly compact = this.breakpoints.isCompact;
  protected readonly navOpen = signal(false);
  protected readonly sidenavOpened = computed(() => !this.compact() || this.navOpen());
  protected readonly initials = computed(() => initialsOf(this.auth.user()?.displayName ?? ''));

  constructor() {
    // Close the overlay navigation after navigating, and move focus to the new page's content for screen readers.
    // Only a new page moves focus: query-only navigations (search, filters, paging, tabs) keep it where it is, e.g. in
    // the search box the admin is typing in.
    let lastPath: string | null = null;
    this.router.events
      .pipe(
        filter((event): event is NavigationEnd => event instanceof NavigationEnd),
        takeUntilDestroyed(),
      )
      .subscribe((event) => {
        this.navOpen.set(false);
        const path = pathOf(event.urlAfterRedirects);
        if (path !== lastPath) {
          lastPath = path;
          this.main().nativeElement.focus({ preventScroll: true });
        }
      });

    // Leaving compact mode resets the overlay state.
    effect(() => {
      if (!this.compact()) {
        this.navOpen.set(false);
      }
    });

    afterNextRender(() => {
      this.syncDemoClock();
      interval(CLOCK_SYNC_MS)
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe(() => {
          if (this.document.visibilityState === 'visible') {
            this.syncDemoClock();
          }
        });
    });
  }

  protected toggleNav(): void {
    this.navOpen.update((open) => !open);
  }

  protected onSidenavClosed(): void {
    this.navOpen.set(false);
  }

  protected openDemoTools(): void {
    // Loaded on demand: only admins in Development/Demo ever open it.
    void import('../../features/admin/demo-tools/demo-tools-dialog.component').then(({ DemoToolsDialogComponent }) =>
      this.dialog.open(DemoToolsDialogComponent, {
        width: '560px',
        maxWidth: 'calc(100vw - 32px)',
        autoFocus: 'first-tabbable',
        restoreFocus: true,
      }),
    );
  }

  protected logout(): void {
    void this.auth.logout();
  }

  private syncDemoClock(): void {
    this.demoClock.sync().pipe(takeUntilDestroyed(this.destroyRef)).subscribe();
  }
}

/** The URL without its query string and fragment. */
function pathOf(url: string): string {
  return url.split(/[?#]/, 1)[0];
}

function initialsOf(name: string): string {
  const parts = name.trim().split(/\s+/).filter(Boolean);
  const letters = parts.length > 1 ? [parts[0], parts[parts.length - 1]] : parts;
  return letters
    .map((part) => Array.from(part)[0] ?? '')
    .join('')
    .toLocaleUpperCase();
}
