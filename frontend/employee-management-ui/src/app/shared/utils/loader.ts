import { Signal, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { BehaviorSubject, catchError, combineLatest, map, Observable, of, switchMap } from 'rxjs';

import { problemMessage } from '../../core/models/problem-details';

/** State of a data view: the last value, whether a request is running, and the last error message. */
export interface Loader<T> {
  readonly value: Signal<T | null>;
  readonly loading: Signal<boolean>;
  readonly error: Signal<string | null>;
  /** Runs the request again with the current query (Retry buttons, after an action). */
  reload(): void;
  /** Replaces the value locally, e.g. with the response of an update. */
  set(value: T): void;
}

type Outcome<T> = { ok: true; value: T } | { ok: false; message: string };

/**
 * Loads data for a view whenever `query` changes (latest wins: older requests are cancelled). The previous value stays
 * visible while the next page loads, so tables don't flash. Must be called in an injection context (a field
 * initializer or the constructor); the subscription ends with the component.
 */
export function createLoader<Q, T>(query: Signal<Q>, fetch: (query: Q) => Observable<T>): Loader<T> {
  const value = signal<T | null>(null);
  const loading = signal(true);
  const error = signal<string | null>(null);
  const reload$ = new BehaviorSubject<void>(undefined);

  combineLatest([toObservable(query), reload$])
    .pipe(
      switchMap(([current]) => {
        loading.set(true);
        error.set(null);
        return fetch(current).pipe(
          map((result): Outcome<T> => ({ ok: true, value: result })),
          catchError((failure: unknown) => of<Outcome<T>>({ ok: false, message: problemMessage(failure) })),
        );
      }),
      takeUntilDestroyed(),
    )
    .subscribe((outcome) => {
      loading.set(false);
      if (outcome.ok) {
        value.set(outcome.value);
      } else {
        error.set(outcome.message);
      }
    });

  return {
    value: value.asReadonly(),
    loading: loading.asReadonly(),
    error: error.asReadonly(),
    reload: () => reload$.next(),
    set: (next: T) => value.set(next),
  };
}
