import { AbstractControl, ValidatorFn } from '@angular/forms';

/** Like Validators.pattern, but with a message that says what to enter. */
export const matches = (pattern: RegExp, message: string): ValidatorFn => (control) =>
  !control.value || pattern.test(control.value) ? null : { message };

/** The same rules as the API's password policy. */
export const strongPassword: ValidatorFn = (control: AbstractControl) => {
  const value: string = control.value ?? '';
  if (!value) return null;
  const ok = value.length >= 10 && /[a-z]/.test(value) && /[A-Z]/.test(value) && /\d/.test(value) && /[^A-Za-z0-9]/.test(value);
  return ok ? null : { message: 'Use 10 or more characters with upper and lower case letters, a number and a symbol.' };
};

export const notBlank: ValidatorFn = (control) => (String(control.value ?? '').trim() ? null : { required: true });

export const MAX_FILE_SIZE = 5 * 1024 * 1024;

/** A quick check before uploading. The API checks again, and looks at the content as well. */
export function fileProblem(file: File): string | null {
  if (!/\.(pdf|jpe?g|png)$/i.test(file.name)) return 'Choose a PDF, JPG or PNG file.';
  if (file.size === 0) return 'This file is empty.';
  if (file.size > MAX_FILE_SIZE) return 'The file must be 5 MB or smaller.';
  return null;
}

export const personName = matches(/^\p{L}[\p{L}\p{M} .'-]*$/u, 'Use letters, spaces, dots, apostrophes and hyphens only.');

/** For a yyyy-mm-dd value from a date input. */
export const adult: ValidatorFn = (control) => {
  const value: string = control.value ?? '';
  if (!value) return null;
  if (value < '1900-01-01') return { message: 'Enter a valid date of birth.' };
  const [year, month, day] = value.split('-').map(Number);
  const birthday = new Date(year + 18, month - 1, day);
  return birthday <= new Date() ? null : { message: 'You must be at least 18 years old.' };
};
