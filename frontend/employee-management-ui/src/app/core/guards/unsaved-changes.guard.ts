import { inject } from '@angular/core';
import { CanDeactivateFn } from '@angular/router';

import { ConfirmDialogService } from '../../shared/ui/confirm-dialog.component';

/** A screen with a form that can lose edits on navigation. */
export interface HasUnsavedChanges {
  hasUnsavedChanges(): boolean;
}

/** Asks before leaving a form with unsaved edits (PLAN §9.2: edit screens use an unsaved-changes guard). */
export const unsavedChangesGuard: CanDeactivateFn<HasUnsavedChanges> = (component) => {
  if (!component.hasUnsavedChanges()) {
    return true;
  }
  return inject(ConfirmDialogService).confirm({
    title: 'Discard your changes?',
    message: 'You have unsaved changes on this page. If you leave now, they will be lost.',
    confirmText: 'Discard changes',
    cancelText: 'Keep editing',
    tone: 'danger',
    icon: 'edit_off',
  });
};
