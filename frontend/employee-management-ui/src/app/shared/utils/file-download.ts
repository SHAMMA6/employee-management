import { HttpResponse } from '@angular/common/http';

/**
 * Saves a blob response (requested with `responseType: 'blob', observe: 'response'`) as a file, using the name from
 * `Content-Disposition` (PLAN §9.3). The API exposes that header through CORS for cross-origin setups.
 */
export function saveResponseAsFile(
  response: HttpResponse<Blob>,
  fallbackName: string,
  doc: Document = document,
): string {
  const fileName = fileNameFromContentDisposition(response.headers.get('Content-Disposition')) ?? fallbackName;
  const blob = response.body ?? new Blob();
  const url = URL.createObjectURL(blob);
  try {
    const anchor = doc.createElement('a');
    anchor.href = url;
    anchor.download = fileName;
    anchor.rel = 'noopener';
    anchor.style.display = 'none';
    doc.body.appendChild(anchor);
    anchor.click();
    anchor.remove();
  } finally {
    // Let the click start the download before the URL is released.
    setTimeout(() => URL.revokeObjectURL(url), 0);
  }
  return fileName;
}

/** Reads the file name from a Content-Disposition header (RFC 6266: `filename*` wins over `filename`). */
export function fileNameFromContentDisposition(header: string | null | undefined): string | null {
  if (!header) {
    return null;
  }

  const extended = /filename\*\s*=\s*([^;]+)/i.exec(header);
  if (extended) {
    const value = extended[1].trim().replace(/^"(.*)"$/, '$1');
    const encoded = value.includes("''") ? value.slice(value.indexOf("''") + 2) : value;
    try {
      const decoded = decodeURIComponent(encoded);
      if (decoded) {
        return sanitizeFileName(decoded);
      }
    } catch {
      // Fall back to the plain filename parameter.
    }
  }

  const plain = /filename\s*=\s*("([^"]*)"|[^;]+)/i.exec(header);
  const name = plain ? (plain[2] ?? plain[1]).trim() : '';
  return name ? sanitizeFileName(name) : null;
}

function sanitizeFileName(name: string): string {
  // Never let a header choose a path.
  return name.replace(/[/\\]/g, '_');
}
