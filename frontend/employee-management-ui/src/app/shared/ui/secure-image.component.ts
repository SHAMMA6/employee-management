import { HttpClient, HttpErrorResponse, HttpStatusCode } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, effect, inject, input, output, signal } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { Subscription } from 'rxjs';

import { backgroundRequest } from '../../core/http/http-context.tokens';
import { SkeletonComponent } from './skeleton.component';

type ImageState = 'loading' | 'ready' | 'missing' | 'error';

/**
 * Shows an image served by an authorized API endpoint (signatures, PLAN §9.3): fetched as a blob with the bearer
 * token, displayed through an object URL that is revoked on change and on destroy. Change `version` to reload.
 */
@Component({
  selector: 'app-secure-image',
  imports: [MatIconModule, SkeletonComponent],
  template: `
    @switch (state()) {
      @case ('loading') {
        <app-skeleton [lines]="1" height="96px" label="Loading image" />
      }
      @case ('ready') {
        <img [src]="objectUrl()" [alt]="alt()" />
      }
      @case ('missing') {
        <p class="note"><mat-icon aria-hidden="true">hide_image</mat-icon>{{ missingText() }}</p>
      }
      @case ('error') {
        <p class="note"><mat-icon aria-hidden="true">broken_image</mat-icon>The image could not be loaded.</p>
      }
    }
  `,
  styles: `
    :host {
      display: block;
    }
    img {
      display: block;
      max-width: 100%;
      max-height: 160px;
      object-fit: contain;
      border-radius: 8px;
      background: #fff;
      border: 1px solid var(--mat-sys-outline-variant);
    }
    .note {
      display: flex;
      align-items: center;
      gap: 8px;
      margin: 0;
      color: var(--mat-sys-on-surface-variant);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SecureImageComponent {
  private readonly http = inject(HttpClient);

  /** Relative API URL, e.g. /api/employees/{id}/signature. */
  readonly src = input.required<string>();
  readonly alt = input.required<string>();
  readonly version = input<string | number | null>(null);
  readonly missingText = input('No image on file.');
  /** Emits when the endpoint answers 404 (nothing on file). */
  readonly missing = output<void>();

  protected readonly state = signal<ImageState>('loading');
  protected readonly objectUrl = signal<string | null>(null);
  private request: Subscription | null = null;

  constructor() {
    effect(() => {
      const url = this.src();
      this.version();
      this.load(url);
    });
    inject(DestroyRef).onDestroy(() => {
      this.request?.unsubscribe();
      this.release();
    });
  }

  private load(url: string): void {
    this.request?.unsubscribe();
    this.state.set('loading');
    // Cache-busting is unnecessary: the API sends no-store for signatures.
    this.request = this.http.get(url, { responseType: 'blob', context: backgroundRequest() }).subscribe({
      next: (blob) => {
        this.release();
        this.objectUrl.set(URL.createObjectURL(blob));
        this.state.set('ready');
      },
      error: (error: unknown) => {
        this.release();
        const notFound = error instanceof HttpErrorResponse && error.status === HttpStatusCode.NotFound;
        this.state.set(notFound ? 'missing' : 'error');
        if (notFound) {
          this.missing.emit();
        }
      },
    });
  }

  private release(): void {
    const current = this.objectUrl();
    if (current) {
      URL.revokeObjectURL(current);
      this.objectUrl.set(null);
    }
  }
}
