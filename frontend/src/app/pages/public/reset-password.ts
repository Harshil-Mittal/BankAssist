import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { AbstractControl, NonNullableFormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { Router, RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { applyServerErrors, fieldError } from '../../core/errors';
import { strongPassword } from '../../core/validators';
import { AuthLayout } from '../../shared/auth-layout';

/** Both password fields must hold the same text. */
export const samePasswords = (group: AbstractControl): ValidationErrors | null => {
  const confirm = group.get('confirmPassword')!;
  const differs = confirm.value && group.get('newPassword')!.value !== confirm.value;
  if (differs) confirm.setErrors({ ...confirm.errors, message: 'The passwords do not match.' });
  else if (confirm.hasError('message')) confirm.setErrors(null);
  return null;
};

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AuthLayout, MatButtonModule, MatFormFieldModule, MatInput, ReactiveFormsModule, RouterLink],
  template: `
    <app-auth-layout lead="Online banking">
      @if (email() && token()) {
        <form class="stack" [formGroup]="form" (ngSubmit)="submit()">
          <h1>Choose a new password</h1>
          <p class="muted">For {{ email() }}. You will be signed out on every device.</p>
          @if (problem()) {
            <div class="notice bad" role="alert">{{ problem() }} <a routerLink="/forgot-password" [queryParams]="{ email: email() }">Get a new link</a></div>
          }
          <mat-form-field subscriptSizing="dynamic">
            <mat-label>New password</mat-label>
            <input matInput type="password" formControlName="newPassword" autocomplete="new-password" maxlength="128">
            <mat-hint>10 or more characters with upper and lower case letters, a number and a symbol</mat-hint>
            <mat-error>{{ error(form.controls.newPassword) }}</mat-error>
          </mat-form-field>
          <mat-form-field>
            <mat-label>Confirm new password</mat-label>
            <input matInput type="password" formControlName="confirmPassword" autocomplete="new-password" maxlength="128">
            <mat-error>{{ error(form.controls.confirmPassword) }}</mat-error>
          </mat-form-field>
          <button matButton="filled" type="submit" [disabled]="busy()">{{ busy() ? 'Saving…' : 'Set new password' }}</button>
        </form>
      } @else {
        <div class="stack">
          <h1>This link is incomplete</h1>
          <p class="muted">Open the link from the email again, or ask for a new one.</p>
          <a matButton="filled" routerLink="/forgot-password">Get a new link</a>
        </div>
      }
    </app-auth-layout>
  `,
  styles: `form, div.stack { width: 100%; } button, a[matButton] { height: 44px; }`,
})
export class ResetPassword {
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  readonly email = input<string>();
  readonly token = input<string>();

  protected readonly form = inject(NonNullableFormBuilder).group(
    { newPassword: ['', [Validators.required, strongPassword]], confirmPassword: ['', Validators.required] },
    { validators: samePasswords },
  );
  protected readonly busy = signal(false);
  protected readonly problem = signal('');
  protected readonly error = fieldError;

  protected async submit(): Promise<void> {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.busy()) return;
    this.busy.set(true);
    this.problem.set('');
    try {
      await this.api.resetPassword(this.email()!, this.token()!, this.form.controls.newPassword.value);
      await this.router.navigate(['/login'], { queryParams: { reset: 1 } });
    } catch (error) {
      this.problem.set(applyServerErrors(this.form, error) ?? '');
    } finally {
      this.busy.set(false);
    }
  }
}
