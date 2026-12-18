import { HttpResourceRef } from '@angular/common/http';
import { Signal, linkedSignal } from '@angular/core';

/** The resource's value, which stays on screen while a changed filter or page loads its replacement. */
export const latest = <T>(resource: HttpResourceRef<T | undefined>): Signal<T | undefined> =>
  linkedSignal<T | undefined, T | undefined>({
    source: () => (resource.hasValue() ? resource.value() : undefined),
    computation: (value, previous) => value ?? previous?.value,
  }).asReadonly();

/** Query parameters without the filters that are not set. */
export const withoutBlanks = (params: Record<string, string | number | boolean>) =>
  Object.fromEntries(Object.entries(params).filter(([, value]) => value !== '' && value !== false));
