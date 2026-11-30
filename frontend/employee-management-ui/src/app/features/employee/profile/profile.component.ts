import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';

import { inlineErrors } from '../../../core/http/http-context.tokens';
import { MyProfile, SignatureInfo } from '../../../core/models/api.models';
import { ErrorPanelComponent } from '../../../shared/ui/error-panel.component';
import { PageHeaderComponent } from '../../../shared/ui/page-header.component';
import { SecureImageComponent } from '../../../shared/ui/secure-image.component';
import { SkeletonComponent } from '../../../shared/ui/skeleton.component';
import { createLoader } from '../../../shared/utils/loader';
import { MeApi } from '../data/me.api';
import { SignatureCaptureComponent } from './signature-capture.component';

/**
 * My profile (spec §4.2: name, phone, masked National ID, calculated age and signature). Identity fields are
 * read-only (D-11). Without a signature the employee can upload or draw one; once one is on file only an
 * administrator can change it (D-10).
 */
@Component({
  selector: 'app-profile',
  imports: [
    MatIconModule,
    ErrorPanelComponent,
    PageHeaderComponent,
    SecureImageComponent,
    SignatureCaptureComponent,
    SkeletonComponent,
  ],
  template: `
    <section class="page">
      <app-page-header title="My profile" subtitle="Your details as recorded by the administrator." />

      @if (profile.error(); as error) {
        <app-error-panel title="Couldn't load your profile" [message]="error" (retry)="profile.reload()" />
      } @else {
        @if (profile.value(); as p) {
          <div class="layout">
            <section class="card" aria-labelledby="details-heading">
              <h2 id="details-heading"><mat-icon aria-hidden="true">badge</mat-icon>Personal details</h2>
              <dl class="facts">
                <dt>Name</dt>
                <dd>{{ p.fullName }}</dd>
                <dt>Employee number</dt>
                <dd>{{ p.employeeNumber }}</dd>
                <dt>Email</dt>
                <dd>{{ p.email }}</dd>
                <dt>Phone</dt>
                <dd>{{ p.phoneNumber }}</dd>
                <dt>National ID</dt>
                <dd>{{ p.maskedNationalId }}</dd>
                <dt>Date of birth</dt>
                <dd>{{ p.dateOfBirth }}</dd>
                <dt>Age</dt>
                <dd>{{ p.age }} years</dd>
              </dl>
              <p class="note">
                <mat-icon aria-hidden="true">lock</mat-icon>
                These details are protected. Contact your administrator if anything needs to change.
              </p>
            </section>

            <section class="card" aria-labelledby="signature-heading">
              <h2 id="signature-heading"><mat-icon aria-hidden="true">draw</mat-icon>Signature</h2>
              @if (p.hasSignature) {
                <app-secure-image
                  [src]="signatureUrl"
                  alt="Your signature"
                  [version]="signatureVersion()"
                  missingText="No signature on file."
                />
                <p class="note">
                  <mat-icon aria-hidden="true">info</mat-icon>
                  A signature is on file. Contact the administrator to change it.
                </p>
              } @else {
                <p class="intro">Add your signature by uploading an image or drawing it.</p>
                <app-signature-capture (saved)="onSaved(p, $event)" />
              }
            </section>
          </div>
        } @else {
          <app-skeleton [lines]="7" height="28px" label="Loading your profile" />
        }
      }
    </section>
  `,
  styleUrl: './profile.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProfileComponent {
  private readonly api = inject(MeApi);

  protected readonly signatureUrl = this.api.signatureUrl;
  protected readonly signatureVersion = signal(0);
  private readonly trigger = signal(0);
  protected readonly profile = createLoader(this.trigger, () => this.api.profile(inlineErrors()));

  protected onSaved(profile: MyProfile, info: SignatureInfo): void {
    this.profile.set({ ...profile, hasSignature: info.hasSignature, canUploadSignature: false });
    this.signatureVersion.update((version) => version + 1);
  }
}
