import { Pipe, PipeTransform } from '@angular/core';

/** Minutes → "7h 30m" ("45m", "8h", "0m"); null/undefined → the placeholder (default "—"). */
export function formatDuration(minutes: number | null | undefined, placeholder = '—'): string {
  if (minutes === null || minutes === undefined || !Number.isFinite(minutes)) {
    return placeholder;
  }
  const total = Math.max(0, Math.floor(minutes));
  const hours = Math.floor(total / 60);
  const rest = total % 60;
  if (hours === 0) {
    return `${rest}m`;
  }
  return rest === 0 ? `${hours}h` : `${hours}h ${rest}m`;
}

@Pipe({ name: 'duration' })
export class DurationPipe implements PipeTransform {
  transform(minutes: number | null | undefined, placeholder = '—'): string {
    return formatDuration(minutes, placeholder);
  }
}
