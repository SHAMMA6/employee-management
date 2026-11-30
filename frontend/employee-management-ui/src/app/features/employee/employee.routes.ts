import { Routes } from '@angular/router';

// "My workspace" (PLAN §9.2): employees, and admins linked to an employee profile (D-12). Reached only through
// employeeProfileGuard (canMatch) in app.routes.ts. Placeholders until P7 builds the screens.
const placeholder = () =>
  import('../placeholder/feature-placeholder.component').then((m) => m.FeaturePlaceholderComponent);

export const EMPLOYEE_ROUTES: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
  {
    path: 'dashboard',
    title: 'My dashboard',
    loadComponent: placeholder,
    data: { heading: 'My dashboard', description: 'Check in, check out, and see your week.' },
  },
  {
    path: 'attendance',
    title: 'My attendance',
    loadComponent: placeholder,
    data: { heading: 'My attendance', description: 'Your attendance history, week by week.' },
  },
  {
    path: 'profile',
    title: 'My profile',
    loadComponent: placeholder,
    data: { heading: 'My profile', description: 'Your details and signature.' },
  },
];
