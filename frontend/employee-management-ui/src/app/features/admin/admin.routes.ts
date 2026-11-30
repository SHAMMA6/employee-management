import { Routes } from '@angular/router';

// Admin area (PLAN §9.2). Reached only through roleGuard('Admin') (canMatch) in app.routes.ts.
// The screens are placeholders until P6 replaces each loadComponent with the real feature.
const placeholder = () =>
  import('../placeholder/feature-placeholder.component').then((m) => m.FeaturePlaceholderComponent);

export const ADMIN_ROUTES: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
  {
    path: 'dashboard',
    title: 'Dashboard',
    loadComponent: placeholder,
    data: { heading: 'Dashboard', description: 'Attendance KPIs, trends and today at a glance.' },
  },
  {
    path: 'employees',
    title: 'Employees',
    loadComponent: placeholder,
    data: { heading: 'Employees', description: 'Create, edit, activate, deactivate and delete employees.' },
  },
  {
    path: 'employees/new',
    title: 'New employee',
    loadComponent: placeholder,
    data: { heading: 'New employee' },
  },
  {
    path: 'employees/:id',
    title: 'Employee details',
    loadComponent: placeholder,
    data: { heading: 'Employee details' },
  },
  {
    path: 'employees/:id/edit',
    title: 'Edit employee',
    loadComponent: placeholder,
    data: { heading: 'Edit employee' },
  },
  {
    path: 'attendance',
    title: 'Attendance',
    loadComponent: placeholder,
    data: { heading: 'Attendance', description: 'Daily board, history with export, and weekly summaries.' },
  },
  {
    path: 'audit-logs',
    title: 'Audit log',
    loadComponent: placeholder,
    data: { heading: 'Audit log', description: 'Who changed what, and when.' },
  },
];
