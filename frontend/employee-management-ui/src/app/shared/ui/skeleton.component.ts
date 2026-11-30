import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/**
 * Shimmering placeholder blocks shown while data loads (spec §10: skeleton screens). Announced once as "Loading…"
 * to screen readers; the blocks themselves are decorative. The shimmer stops under prefers-reduced-motion.
 */
@Component({
  selector: 'app-skeleton',
  template: `
    <span class="visually-hidden">{{ label() }}</span>
    @for (line of lineList(); track line) {
      <span class="block" aria-hidden="true" [style.height]="height()" [style.width]="widthFor(line)"></span>
    }
  `,
  host: { role: 'status', '[attr.aria-busy]': 'true' },
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 10px;
    }
    .block {
      display: block;
      border-radius: 6px;
      background: linear-gradient(
        90deg,
        var(--mat-sys-surface-container-high) 0%,
        var(--mat-sys-surface-container-highest) 50%,
        var(--mat-sys-surface-container-high) 100%
      );
      background-size: 200% 100%;
      animation: shimmer 1.4s ease-in-out infinite;
    }
    @keyframes shimmer {
      from {
        background-position: 100% 0;
      }
      to {
        background-position: -100% 0;
      }
    }
    @media (prefers-reduced-motion: reduce) {
      .block {
        animation: none;
      }
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SkeletonComponent {
  readonly lines = input(3);
  readonly height = input('16px');
  readonly label = input('Loading…');

  protected readonly lineList = computed(() => Array.from({ length: Math.max(1, this.lines()) }, (_, i) => i));

  protected widthFor(index: number): string {
    // Vary the widths a little so it reads as text, and keep the last line short.
    const count = this.lineList().length;
    if (count > 1 && index === count - 1) {
      return '60%';
    }
    return index % 2 === 0 ? '100%' : '85%';
  }
}
