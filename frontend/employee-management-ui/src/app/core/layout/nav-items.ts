import { CurrentUser } from '../models/api.models';

export interface NavItem {
  label: string;
  icon: string;
  link: string;
}

export interface NavSection {
  title: string | null;
  items: NavItem[];
}

const ADMIN_ITEMS: NavItem[] = [
  { label: 'Dashboard', icon: 'dashboard', link: '/admin/dashboard' },
  { label: 'Employees', icon: 'group', link: '/admin/employees' },
  { label: 'Attendance', icon: 'event_available', link: '/admin/attendance' },
  { label: 'Audit log', icon: 'manage_history', link: '/admin/audit-logs' },
];

const WORKSPACE_ITEMS: NavItem[] = [
  { label: 'My dashboard', icon: 'home', link: '/me/dashboard' },
  { label: 'My attendance', icon: 'calendar_month', link: '/me/attendance' },
  { label: 'My profile', icon: 'person', link: '/me/profile' },
];

/**
 * Role-based navigation (PLAN §9.2): admins get the admin area, and "My workspace" too when their account is linked
 * to an employee profile (D-12). Employees get only their workspace. Hiding a link is UX only; the API enforces access.
 */
export function navSectionsFor(user: CurrentUser | null): NavSection[] {
  if (!user) {
    return [];
  }
  const sections: NavSection[] = [];
  const isAdmin = user.roles.includes('Admin');
  if (isAdmin) {
    sections.push({ title: 'Administration', items: ADMIN_ITEMS });
  }
  if (user.employeeId) {
    sections.push({ title: isAdmin ? 'My workspace' : null, items: WORKSPACE_ITEMS });
  }
  return sections;
}
