import { ChangeDetectionStrategy, Component } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';

import { EmptyStateComponent } from '../../shared/ui/empty-state.component';

/** 404 page for unknown routes. */
@Component({
  selector: 'app-not-found',
  imports: [EmptyStateComponent, MatButtonModule, RouterLink],
  template: `
    <main class="page">
      <h1 class="visually-hidden">Page not found</h1>
      <app-empty-state
        icon="explore_off"
        title="Page not found"
        message="The page you are looking for doesn't exist or has moved."
      >
        <a mat-flat-button routerLink="/">Go to the home page</a>
      </app-empty-state>
    </main>
  `,
  styles: `
    :host {
      display: block;
      min-height: 100%;
      background: var(--mat-sys-surface);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NotFoundComponent {}
