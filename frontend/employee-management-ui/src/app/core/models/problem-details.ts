import { HttpErrorResponse } from '@angular/common/http';

/** RFC 9457 ProblemDetails as returned by the API (PLAN §6.5), with the app's `code` and `traceId`. */
export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  instance?: string;
  code?: string;
  traceId?: string;
  /** Validation errors keyed by camelCase field name. */
  errors?: Record<string, string[]>;
}

export const NETWORK_ERROR_MESSAGE = 'Cannot reach the server. Check your connection and try again.';
export const GENERIC_ERROR_MESSAGE = 'Something went wrong. Please try again.';

/** Extracts the ProblemDetails body from an HTTP error (JSON object or JSON text), or null. */
export function toProblemDetails(error: unknown): ProblemDetails | null {
  const body = error instanceof HttpErrorResponse ? error.error : error;
  if (typeof body === 'string') {
    try {
      return asProblem(JSON.parse(body));
    } catch {
      return null;
    }
  }
  return asProblem(body);
}

/** The `code` of an API error (e.g. 'attendance.already_checked_in'), or null. */
export function problemCode(error: unknown): string | null {
  return toProblemDetails(error)?.code ?? null;
}

/** A user-facing message for an API error: the server's `detail` verbatim when present (D-29). */
export function problemMessage(error: unknown, fallback = GENERIC_ERROR_MESSAGE): string {
  if (error instanceof HttpErrorResponse && error.status === 0) {
    return NETWORK_ERROR_MESSAGE;
  }
  const problem = toProblemDetails(error);
  return problem?.detail?.trim() || problem?.title?.trim() || fallback;
}

/** Reads a ProblemDetails from an error whose body is a Blob (file downloads use responseType 'blob'). */
export async function readBlobProblem(error: HttpErrorResponse): Promise<ProblemDetails | null> {
  if (!(error.error instanceof Blob)) {
    return toProblemDetails(error);
  }
  try {
    return asProblem(JSON.parse(await error.error.text()));
  } catch {
    return null;
  }
}

function asProblem(value: unknown): ProblemDetails | null {
  return value !== null && typeof value === 'object' && !Array.isArray(value) ? (value as ProblemDetails) : null;
}
