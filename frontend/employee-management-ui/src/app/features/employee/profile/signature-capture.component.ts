import { ChangeDetectionStrategy, Component, DestroyRef, inject, output, signal, viewChild } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatTabsModule } from '@angular/material/tabs';

import { SignatureInfo } from '../../../core/models/api.models';
import { problemMessage } from '../../../core/models/problem-details';
import { NotificationService } from '../../../core/services/notification.service';
import { SIGNATURE_ACCEPT, validateSignatureFile } from '../../../shared/utils/signature-file';
import { MeApi } from '../data/me.api';
import { SignaturePadComponent } from './signature-pad.component';

/**
 * Lets an employee without a signature add one (spec §4.2 "signature capture"; D-10): upload a PNG/JPEG (drag & drop
 * or file picker, previewed and checked first) or draw it. The API validates again, re-encodes it and allows it only
 * while none is on file.
 */
@Component({
  selector: 'app-signature-capture',
  imports: [MatButtonModule, MatIconModule, MatProgressSpinnerModule, MatTabsModule, SignaturePadComponent],
  templateUrl: './signature-capture.component.html',
  styleUrl: './signature-capture.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SignatureCaptureComponent {
  private readonly api = inject(MeApi);
  private readonly notifications = inject(NotificationService);
  protected readonly pad = viewChild(SignaturePadComponent);

  readonly saved = output<SignatureInfo>();

  protected readonly accept = SIGNATURE_ACCEPT;
  protected readonly file = signal<File | null>(null);
  protected readonly previewUrl = signal<string | null>(null);
  protected readonly dragging = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly saving = signal(false);

  constructor() {
    inject(DestroyRef).onDestroy(() => this.releasePreview());
  }

  protected onPicked(input: HTMLInputElement): void {
    this.select(input.files?.[0] ?? null);
    input.value = '';
  }

  protected onDragOver(event: DragEvent): void {
    event.preventDefault();
    this.dragging.set(true);
  }

  protected onDrop(event: DragEvent): void {
    event.preventDefault();
    this.dragging.set(false);
    this.select(event.dataTransfer?.files?.[0] ?? null);
  }

  protected clearFile(): void {
    this.releasePreview();
    this.file.set(null);
    this.error.set(null);
  }

  protected saveUpload(): void {
    const file = this.file();
    if (file) {
      this.upload(file);
    }
  }

  protected async saveDrawing(): Promise<void> {
    const file = await this.pad()?.toFile();
    if (!file) {
      this.error.set('Draw your signature first.');
      return;
    }
    const invalid = validateSignatureFile(file);
    if (invalid) {
      this.error.set(invalid);
      return;
    }
    this.upload(file);
  }

  protected onTabChange(): void {
    this.error.set(null);
  }

  private select(file: File | null): void {
    this.clearFile();
    if (!file) {
      return;
    }
    const invalid = validateSignatureFile(file);
    if (invalid) {
      this.error.set(invalid);
      return;
    }
    this.file.set(file);
    this.previewUrl.set(URL.createObjectURL(file));
  }

  private upload(file: File): void {
    this.saving.set(true);
    this.error.set(null);
    this.api.uploadSignature(file).subscribe({
      next: (info) => {
        this.saving.set(false);
        this.notifications.success('Your signature was saved.');
        this.saved.emit(info);
      },
      error: (error: unknown) => {
        this.saving.set(false);
        this.error.set(problemMessage(error));
      },
    });
  }

  private releasePreview(): void {
    const url = this.previewUrl();
    if (url) {
      URL.revokeObjectURL(url);
      this.previewUrl.set(null);
    }
  }
}
