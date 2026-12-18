import { HttpErrorResponse } from '@angular/common/http';
import { AbstractControl, FormGroup } from '@angular/forms';

interface ProblemDetails { title?: string; detail?: string; errors?: Record<string, string[]>; }

const problemOf = (error: unknown): ProblemDetails | null =>
  error instanceof HttpErrorResponse && error.error && typeof error.error === 'object' ? (error.error as ProblemDetails) : null;

/** A sentence that can be shown to the user for any failed call. */
export function errorMessage(error: unknown): string {
  const problem = problemOf(error);
  const first = Object.values(problem?.errors ?? {})[0]?.[0];
  if (first) return first;
  if (problem?.detail) return problem.detail;
  if (error instanceof HttpErrorResponse) {
    if (error.status === 0 || error.status === 504) return 'We could not reach BankAssist. Check your connection and try again.';
    if (error.status === 403) return 'You do not have access to this.';
    if (error.status === 404) return 'We could not find what you were looking for.';
    if (error.status === 413) return 'The file is too large. The limit is 5 MB.';
  }
  return 'Something went wrong. Please try again.';
}

/**
 * Puts the API's field errors on the matching form controls. Returns a message for the top of the form,
 * or null if every error found a control.
 */
export function applyServerErrors(form: FormGroup, error: unknown): string | null {
  const errors = problemOf(error)?.errors;
  if (!errors || Object.keys(errors).length === 0) return errorMessage(error);
  const unmatched: string[] = [];
  for (const [field, messages] of Object.entries(errors)) {
    const control = form.get(field);
    if (control) {
      control.setErrors({ server: messages[0] });
      control.markAsTouched();
    } else {
      unmatched.push(messages[0]);
    }
  }
  return unmatched[0] ?? null;
}

/** The text under a form field. */
export function fieldError(control: AbstractControl | null): string {
  const errors = control?.errors;
  if (!errors) return '';
  if (errors['server']) return errors['server'];
  if (errors['required']) return 'This is required.';
  if (errors['email']) return 'Enter a valid email address.';
  if (errors['min']) return `Enter ${format(errors['min'].min)} or more.`;
  if (errors['max']) return `Enter ${format(errors['max'].max)} or less.`;
  if (errors['minlength']) return `Use at least ${errors['minlength'].requiredLength} characters.`;
  if (errors['maxlength']) return `Use at most ${errors['maxlength'].requiredLength} characters.`;
  return errors['message'] ?? 'Check this value.';
}

const format = (value: number) => new Intl.NumberFormat('en-IN').format(value);
