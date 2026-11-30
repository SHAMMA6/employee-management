import { Routes } from '@angular/router';

// "My workspace" (PLAN §9.2): employees, and admins linked to an employee profile (D-12). Reached only through
// employeeProfileGuard (canMatch) in app.routes.ts. The API takes the employee ID from the token for every call.
export const EMPLOYEE_ROUTES: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
  {
    path: 'dashboard',
    title: 'My dashboard',
    loadComponent: () => import('./dashboard/employee-dashboard.component').then((m) => m.EmployeeDashboardComponent),
  },
  {
    path: 'attendance',
    title: 'My attendance',
    loadComponent: () => import('./attendance-history/my-attendance.component').then((m) => m.MyAttendanceComponent),
  },
  {
    path: 'profile',
    title: 'My profile',
    loadComponent: () => import('./profile/profile.component').then((m) => m.ProfileComponent),
  },
];
