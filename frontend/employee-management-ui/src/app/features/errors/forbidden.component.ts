import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';

import { AuthService } from '../../core/auth/auth.service';
import { EmptyStateComponent } from '../../shared/ui/empty-state.component';

/** 403 page: shown when a signed-in user opens a screen their role can't use. */
@Component({
  selector: 'app-forbidden',
  imports: [EmptyStateComponent, MatButtonModule, RouterLink],
  template: `
    <div class="page">
      <h1 class="visually-hidden">Access denied</h1>
      <app-empty-state
        icon="lock"
        title="You don't have access to this page"
        message="Your account's role doesn't include this screen. If you think this is a mistake, contact the administrator."
      >
        @if (home() !== '/forbidden') {
          <a mat-flat-button [routerLink]="home()">Go to my home page</a>
        }
      </app-empty-state>
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ForbiddenComponent {
  private readonly auth = inject(AuthService);
  protected readonly home = computed(() => this.auth.homeUrl());
}
