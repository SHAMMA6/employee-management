// Client-side checks for signature images (PLAN D-10). They mirror the API for instant feedback; the API still checks
// magic bytes, decodes and re-encodes every upload, so a renamed file is rejected there.

export const SIGNATURE_MAX_BYTES = 1024 * 1024;
export const SIGNATURE_ACCEPT = 'image/png,image/jpeg';
export const SIGNATURE_TYPE_MESSAGE = 'Signature must be a PNG or JPEG image.';
export const SIGNATURE_SIZE_MESSAGE = 'Signature must be 1 MB or smaller.';

const ALLOWED_TYPES = ['image/png', 'image/jpeg'];
const ALLOWED_EXTENSIONS = /\.(png|jpe?g)$/i;

/** Returns the error message for an unacceptable file, or null when it may be uploaded. */
export function validateSignatureFile(file: Pick<File, 'name' | 'size' | 'type'>): string | null {
  if (!ALLOWED_TYPES.includes(file.type) || !ALLOWED_EXTENSIONS.test(file.name)) {
    return SIGNATURE_TYPE_MESSAGE;
  }
  if (file.size === 0) {
    return 'The file is empty.';
  }
  return file.size > SIGNATURE_MAX_BYTES ? SIGNATURE_SIZE_MESSAGE : null;
}
