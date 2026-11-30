import { ChangeDetectionStrategy, Component, input } from '@angular/core';

import { EmptyStateComponent } from '../../shared/ui/empty-state.component';
import { PageHeaderComponent } from '../../shared/ui/page-header.component';

/**
 * Temporary lazy-loaded screen for routes whose feature is built in a later phase (P6 admin UI, P7 employee UI).
 * Title and description come from the route's `data`.
 */
@Component({
  selector: 'app-feature-placeholder',
  imports: [PageHeaderComponent, EmptyStateComponent],
  template: `
    <div class="page">
      <app-page-header [title]="heading() ?? 'Coming soon'" [subtitle]="description() ?? null" />
      <app-empty-state
        icon="construction"
        title="This screen is under construction"
        message="It is part of the next build phase. Navigation, sign-in and access rules already work."
      />
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FeaturePlaceholderComponent {
  /** Bound from route data (withComponentInputBinding). */
  readonly heading = input<string>();
  readonly description = input<string>();
}
