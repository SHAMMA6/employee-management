import { provideNativeDateAdapter } from '@angular/material/core';
import { Routes } from '@angular/router';

import { unsavedChangesGuard } from '../../core/guards/unsaved-changes.guard';

// Admin area (PLAN §9.2). Reached only through roleGuard('Admin') (canMatch) in app.routes.ts, so none of these
// chunks load for employees. The API enforces AdminOnly on every endpoint regardless.
export const ADMIN_ROUTES: Routes = [
  {
    path: '',
    // Datepickers in the admin screens work with JS Dates; values are sent as 'yyyy-MM-dd' built from the date parts.
    providers: [provideNativeDateAdapter()],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      {
        path: 'dashboard',
        title: 'Dashboard',
        loadComponent: () => import('./dashboard/dashboard.component').then((m) => m.DashboardComponent),
      },
      {
        path: 'employees',
        title: 'Employees',
        loadComponent: () => import('./employees/employee-list.component').then((m) => m.EmployeeListComponent),
      },
      {
        path: 'employees/new',
        title: 'Add employee',
        canDeactivate: [unsavedChangesGuard],
        loadComponent: () => import('./employees/employee-form.component').then((m) => m.EmployeeFormComponent),
      },
      {
        path: 'employees/:id',
        title: 'Employee details',
        loadComponent: () => import('./employees/employee-details.component').then((m) => m.EmployeeDetailsComponent),
      },
      {
        path: 'employees/:id/edit',
        title: 'Edit employee',
        canDeactivate: [unsavedChangesGuard],
        loadComponent: () => import('./employees/employee-form.component').then((m) => m.EmployeeFormComponent),
      },
      {
        path: 'attendance',
        title: 'Attendance',
        loadComponent: () => import('./attendance/attendance-page.component').then((m) => m.AttendancePageComponent),
      },
      {
        path: 'audit-logs',
        title: 'Audit log',
        loadComponent: () => import('./audit-logs/audit-log.component').then((m) => m.AuditLogComponent),
      },
    ],
  },
];
