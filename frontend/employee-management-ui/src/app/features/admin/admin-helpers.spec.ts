import { FormControl, FormGroup } from '@angular/forms';

import { toHttpParams } from '../../shared/utils/http-params';
import {
  SIGNATURE_SIZE_MESSAGE,
  SIGNATURE_TYPE_MESSAGE,
  validateSignatureFile,
} from '../../shared/utils/signature-file';
import { checkOutAfterCheckInValidator } from './attendance/correction-dialog.component';
import { humanizeField } from './audit-logs/audit-log.component';

describe('admin helpers', () => {
  it('ToHttpParams_SkipsEmptyValuesAndTrims', () => {
    const params = toHttpParams({ page: 1, search: '  lay ', status: null, role: undefined, empty: '' });
    expect(params.keys()).toEqual(['page', 'search']);
    expect(params.get('search')).toBe('lay');
  });

  it('CheckOutAfterCheckIn_RejectsEqualOrEarlierTimes', () => {
    const group = (checkInLocal: string, checkOutLocal: string) =>
      checkOutAfterCheckInValidator(
        new FormGroup({ checkInLocal: new FormControl(checkInLocal), checkOutLocal: new FormControl(checkOutLocal) }),
      );
    expect(group('08:00', '17:00')).toBeNull();
    expect(group('08:00', '')).toBeNull();
    expect(group('08:00', '08:00')).toEqual({ checkOutBeforeCheckIn: true });
    expect(group('09:30', '09:15:00')).toEqual({ checkOutBeforeCheckIn: true });
  });

  it('HumanizeField_MakesAuditFieldNamesReadable', () => {
    expect(humanizeField('NationalId')).toBe('National ID');
    expect(humanizeField('checkOutAtUtc')).toBe('Check out at UTC');
    expect(humanizeField('IsActive')).toBe('Is active');
    expect(humanizeField('CorrectionReason')).toBe('Correction reason');
  });

  it('SignatureFile_AcceptsPngAndJpegUpTo1Mb', () => {
    expect(validateSignatureFile({ name: 'sig.png', type: 'image/png', size: 2048 })).toBeNull();
    expect(validateSignatureFile({ name: 'sig.JPEG', type: 'image/jpeg', size: 1024 * 1024 })).toBeNull();
    expect(validateSignatureFile({ name: 'sig.png', type: 'image/png', size: 1024 * 1024 + 1 })).toBe(
      SIGNATURE_SIZE_MESSAGE,
    );
    expect(validateSignatureFile({ name: 'sig.gif', type: 'image/gif', size: 10 })).toBe(SIGNATURE_TYPE_MESSAGE);
    expect(validateSignatureFile({ name: 'sig.png.exe', type: 'image/png', size: 10 })).toBe(SIGNATURE_TYPE_MESSAGE);
    expect(validateSignatureFile({ name: 'empty.png', type: 'image/png', size: 0 })).toBe('The file is empty.');
  });
});
