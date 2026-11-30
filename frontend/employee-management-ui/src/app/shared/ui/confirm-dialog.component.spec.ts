import { OverlayContainer } from '@angular/cdk/overlay';
import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { provideNoopAnimations } from '@angular/platform-browser/animations';

import { ConfirmDialogService } from './confirm-dialog.component';

describe('ConfirmDialogService', () => {
  let service: ConfirmDialogService;
  let overlay: HTMLElement;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideNoopAnimations()] });
    service = TestBed.inject(ConfirmDialogService);
    overlay = TestBed.inject(OverlayContainer).getContainerElement();
  });

  afterEach(() => TestBed.inject(MatDialog).closeAll());

  const tick = (ms = 0) => new Promise((resolve) => setTimeout(resolve, ms));

  function buttons(): HTMLButtonElement[] {
    return Array.from(overlay.querySelectorAll<HTMLButtonElement>('mat-dialog-actions button'));
  }

  async function open(onResult: (value: boolean) => void): Promise<void> {
    service
      .confirm({
        title: 'Delete Layla Haddad?',
        message: 'The employee is hidden everywhere and can no longer sign in.',
        details: ['Attendance and audit history are kept.'],
        confirmText: 'Delete',
        tone: 'danger',
        icon: 'delete',
      })
      .subscribe(onResult);
    await tick();
  }

  it('ShowsTitleMessageAndConsequences', async () => {
    await open(() => undefined);
    expect(overlay.textContent).toContain('Delete Layla Haddad?');
    expect(overlay.textContent).toContain('can no longer sign in');
    expect(overlay.textContent).toContain('Attendance and audit history are kept.');
    expect(overlay.querySelector('[role="alertdialog"]')).not.toBeNull();
  });

  it('Confirm_EmitsTrue', async () => {
    let result: boolean | undefined;
    await open((value) => (result = value));
    buttons()[1].click();
    await tick();
    expect(result).toBeTrue();
  });

  it('Cancel_EmitsFalse', async () => {
    let result: boolean | undefined;
    await open((value) => (result = value));
    buttons()[0].click();
    await tick();
    expect(result).toBeFalse();
  });

  it('DangerTone_FocusesCancelFirst', async () => {
    await open(() => undefined);
    await tick(20);
    expect(document.activeElement?.textContent?.trim()).toBe('Cancel');
  });
});
