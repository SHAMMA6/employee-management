import { Routes } from '@angular/router';

import {
  authGuard,
  employeeProfileGuard,
  guestGuard,
  homeRedirect,
  passwordChangeGuard,
  roleGuard,
} from './core/guards/auth.guards';

/**
 * Routes (PLAN §9.2). Every feature is lazy. Role areas use canMatch so their chunks never load for other roles;
 * while a temporary password is pending, passwordChangeGuard sends every signed-in screen to /change-password.
 */
export const routes: Routes = [
  {
    path: 'login',
    title: 'Sign in',
    canActivate: [guestGuard],
    loadComponent: () => import('./features/auth/login/login.component').then((m) => m.LoginComponent),
  },
  {
    path: 'change-password',
    title: 'Change password',
    canActivate: [authGuard],
    loadComponent: () =>
      import('./features/auth/change-password/change-password.component').then((m) => m.ChangePasswordComponent),
  },
  {
    path: '',
    loadComponent: () => import('./core/layout/shell.component').then((m) => m.ShellComponent),
    canActivate: [authGuard, passwordChangeGuard],
    canActivateChild: [passwordChangeGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: homeRedirect },
      {
        path: 'admin',
        canMatch: [roleGuard('Admin')],
        loadChildren: () => import('./features/admin/admin.routes').then((m) => m.ADMIN_ROUTES),
      },
      {
        path: 'me',
        canMatch: [employeeProfileGuard],
        loadChildren: () => import('./features/employee/employee.routes').then((m) => m.EMPLOYEE_ROUTES),
      },
      {
        path: 'forbidden',
        title: 'Access denied',
        loadComponent: () => import('./features/errors/forbidden.component').then((m) => m.ForbiddenComponent),
      },
    ],
  },
  {
    path: '**',
    title: 'Page not found',
    loadComponent: () => import('./features/errors/not-found.component').then((m) => m.NotFoundComponent),
  },
];
