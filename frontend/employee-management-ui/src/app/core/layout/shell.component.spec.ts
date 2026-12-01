import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';

import { BreakpointService } from '../services/breakpoint.service';
import { fakeBreakpoints } from '../../testing/admin-fixtures';
import { ShellComponent } from './shell.component';

@Component({
  selector: 'app-search-page',
  template: '<label>Search <input type="search" /></label>',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
class SearchPageComponent {}

describe('ShellComponent', () => {
  let harness: RouterTestingHarness;
  let router: Router;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideNoopAnimations(),
        provideRouter([
          {
            path: '',
            component: ShellComponent,
            children: [
              { path: 'employees', component: SearchPageComponent },
              { path: 'attendance', component: SearchPageComponent },
            ],
          },
        ]),
        { provide: BreakpointService, useValue: fakeBreakpoints(false).service },
      ],
    });
    router = TestBed.inject(Router);
    harness = await RouterTestingHarness.create('/employees');
  });

  afterEach(() => TestBed.inject(HttpTestingController).verify());

  function main(): HTMLElement {
    return harness.routeNativeElement!.querySelector('main')!;
  }

  function searchBox(): HTMLInputElement {
    return harness.routeNativeElement!.querySelector('input')!;
  }

  it('NavigatingToANewPath_MovesFocusToTheMainContent', async () => {
    searchBox().focus();
    expect(document.activeElement).toBe(searchBox());

    await harness.navigateByUrl('/attendance');

    expect(document.activeElement).toBe(main());
  });

  it('QueryOnlyNavigation_KeepsFocusWhereItIs', async () => {
    searchBox().focus();

    // What the employee list does while the admin types (debounced search), and what the attendance tabs do.
    await router.navigate(['/employees'], { queryParams: { search: 'lay' }, replaceUrl: true });
    harness.detectChanges();
    await router.navigate(['/employees'], { queryParams: { search: 'lay', page: 2 }, fragment: 'top' });
    harness.detectChanges();

    expect(router.url).toBe('/employees?search=lay&page=2#top');
    expect(document.activeElement).toBe(searchBox());
  });
});
