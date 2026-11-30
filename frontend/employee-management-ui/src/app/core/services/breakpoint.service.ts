import { BreakpointObserver } from '@angular/cdk/layout';
import { computed, inject, Injectable, Signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { map } from 'rxjs';

export const HANDSET_QUERY = '(max-width: 599.98px)';
export const COMPACT_QUERY = '(max-width: 959.98px)';

/**
 * Layout breakpoints as signals (PLAN §9.5): handset < 600 px (cards, 1-column forms), compact < 960 px (the
 * sidenav becomes an overlay), desktop ≥ 960 px (side navigation, wide tables).
 */
@Injectable({ providedIn: 'root' })
export class BreakpointService {
  private readonly observer = inject(BreakpointObserver);

  readonly isHandset = this.match(HANDSET_QUERY);
  readonly isCompact = this.match(COMPACT_QUERY);
  readonly isDesktop = computed(() => !this.isCompact());

  private match(query: string): Signal<boolean> {
    return toSignal(this.observer.observe(query).pipe(map((state) => state.matches)), {
      initialValue: this.observer.isMatched(query),
    });
  }
}
