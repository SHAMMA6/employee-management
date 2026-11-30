import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { ApplicationConfig, inject, provideAppInitializer, provideZoneChangeDetection } from '@angular/core';
import { MAT_FORM_FIELD_DEFAULT_OPTIONS, MatFormFieldDefaultOptions } from '@angular/material/form-field';
import { MatIconRegistry } from '@angular/material/icon';
import { provideAnimationsAsync } from '@angular/platform-browser/animations/async';
import { provideRouter, TitleStrategy, withComponentInputBinding, withInMemoryScrolling } from '@angular/router';

import { routes } from './app.routes';
import { AuthService } from './core/auth/auth.service';
import { authInterceptor } from './core/http/auth.interceptor';
import { errorInterceptor } from './core/http/error.interceptor';
import { loadingInterceptor } from './core/http/loading.interceptor';
import { refreshInterceptor } from './core/http/refresh.interceptor';
import { AppTitleStrategy } from './core/layout/app-title.strategy';
import { ThemeService } from './core/services/theme.service';

export const appConfig: ApplicationConfig = {
  providers: [
    provideZoneChangeDetection({ eventCoalescing: true }),
    provideRouter(
      routes,
      withComponentInputBinding(),
      withInMemoryScrolling({ scrollPositionRestoration: 'top', anchorScrolling: 'enabled' }),
    ),
    // Order matters (PLAN §9.3): requests flow top → bottom, responses bottom → top. The refresh interceptor sits
    // outside the auth interceptor so a retried request gets the new token; errors reach the toast only after the
    // refresh-and-retry had its chance.
    provideHttpClient(withInterceptors([loadingInterceptor, errorInterceptor, refreshInterceptor, authInterceptor])),
    provideAnimationsAsync(),
    { provide: TitleStrategy, useClass: AppTitleStrategy },
    {
      provide: MAT_FORM_FIELD_DEFAULT_OPTIONS,
      useValue: { appearance: 'outline' } satisfies MatFormFieldDefaultOptions,
    },
    provideAppInitializer(() => {
      // Self-hosted Material Symbols for <mat-icon> ligatures; apply the saved/OS theme before first paint.
      inject(MatIconRegistry).setDefaultFontSetClass('material-symbols-outlined');
      inject(ThemeService);
    }),
    // A page reload restores the session from the HttpOnly refresh cookie before the first route resolves.
    provideAppInitializer(() => inject(AuthService).restoreSession()),
  ],
};
