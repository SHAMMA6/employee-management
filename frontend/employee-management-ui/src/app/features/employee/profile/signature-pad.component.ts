import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  inject,
  NgZone,
  signal,
  viewChild,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import SignaturePad from 'signature_pad';

/** Highest pixel ratio used for the canvas: at the 640 px max width this keeps exports under the 2000 px limit (D-10). */
const MAX_RATIO = 3;

/**
 * Drawing surface for a signature (PLAN §9.4): signature_pad on a canvas scaled to the device pixel ratio so strokes
 * stay sharp, resized with its container (strokes are kept), with undo and clear. Pointer events cover mouse, pen and
 * touch. Exports a PNG on a white background.
 */
@Component({
  selector: 'app-signature-pad',
  imports: [MatButtonModule, MatIconModule],
  template: `
    <div class="surface">
      <canvas #canvas role="img" aria-label="Signature drawing area. Draw with a mouse, pen or finger."></canvas>
      <span class="baseline" aria-hidden="true">Sign above this line</span>
    </div>
    <div class="tools">
      <button mat-button type="button" (click)="undo()" [disabled]="isEmpty()">
        <mat-icon aria-hidden="true">undo</mat-icon>
        Undo
      </button>
      <button mat-button type="button" (click)="clear()" [disabled]="isEmpty()">
        <mat-icon aria-hidden="true">ink_eraser</mat-icon>
        Clear
      </button>
    </div>
  `,
  styles: `
    :host {
      display: block;
    }
    .surface {
      position: relative;
      max-width: 640px;
      height: 200px;
      border: 1px dashed var(--mat-sys-outline);
      border-radius: 12px;
      background: #fff;
      overflow: hidden;
    }
    canvas {
      display: block;
      width: 100%;
      height: 100%;
      touch-action: none;
      cursor: crosshair;
    }
    .baseline {
      position: absolute;
      left: 24px;
      right: 24px;
      bottom: 36px;
      padding-top: 4px;
      border-top: 1px solid #c4c7cc;
      font: var(--mat-sys-body-small);
      color: #5f6368;
      pointer-events: none;
    }
    .tools {
      display: flex;
      gap: 8px;
      margin-top: 8px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SignaturePadComponent {
  private readonly canvas = viewChild.required<ElementRef<HTMLCanvasElement>>('canvas');
  private readonly zone = inject(NgZone);
  private pad: SignaturePad | null = null;

  readonly isEmpty = signal(true);

  constructor() {
    const destroyRef = inject(DestroyRef);
    afterNextRender(() => {
      const canvas = this.canvas().nativeElement;
      // Pointer events fire very often while drawing; keep them out of change detection.
      this.pad = this.zone.runOutsideAngular(
        () => new SignaturePad(canvas, { backgroundColor: 'rgb(255, 255, 255)', penColor: '#0b1f33' }),
      );
      this.pad.addEventListener('endStroke', () => this.zone.run(() => this.isEmpty.set(this.pad?.isEmpty() ?? true)));
      this.resize();

      const observer = new ResizeObserver(() => this.resize());
      observer.observe(canvas);
      destroyRef.onDestroy(() => {
        observer.disconnect();
        this.pad?.off();
      });
    });
  }

  undo(): void {
    if (!this.pad) {
      return;
    }
    const strokes = this.pad.toData();
    strokes.pop();
    this.pad.fromData(strokes);
    this.isEmpty.set(this.pad.isEmpty());
  }

  clear(): void {
    this.pad?.clear();
    this.isEmpty.set(true);
  }

  /** The drawing as a PNG file, or null when nothing is drawn. */
  toFile(name = 'signature.png'): Promise<File | null> {
    const pad = this.pad;
    if (!pad || pad.isEmpty()) {
      return Promise.resolve(null);
    }
    return new Promise((resolve) =>
      this.canvas().nativeElement.toBlob(
        (blob) => resolve(blob ? new File([blob], name, { type: 'image/png' }) : null),
        'image/png',
      ),
    );
  }

  /** Matches the canvas buffer to its CSS size × pixel ratio, then redraws the strokes (resizing clears a canvas). */
  private resize(): void {
    const pad = this.pad;
    const canvas = this.canvas().nativeElement;
    if (!pad || canvas.offsetWidth === 0) {
      return;
    }
    const ratio = Math.min(Math.max(window.devicePixelRatio || 1, 1), MAX_RATIO);
    const width = Math.round(canvas.offsetWidth * ratio);
    const height = Math.round(canvas.offsetHeight * ratio);
    if (canvas.width === width && canvas.height === height) {
      return;
    }
    const strokes = pad.toData();
    canvas.width = width;
    canvas.height = height;
    canvas.getContext('2d')?.scale(ratio, ratio);
    pad.clear();
    pad.fromData(strokes);
  }
}
