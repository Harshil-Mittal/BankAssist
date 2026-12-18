import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { applyServerErrors, fieldError } from '../../core/errors';
import { personName, strongPassword } from '../../core/validators';
import { AuthLayout } from '../../shared/auth-layout';

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AuthLayout, MatButtonModule, MatFormFieldModule, MatInput, ReactiveFormsModule, RouterLink],
  template: `
    <app-auth-layout lead="Open an account online">
      <form class="stack" [formGroup]="form" (ngSubmit)="submit()">
        <div><h1>Open an account</h1><p class="muted">Create your sign-in first. You choose a product after that.</p></div>
        @if (problem()) { <div class="notice bad" role="alert">{{ problem() }}</div> }
        <mat-form-field>
          <mat-label>Full name, as on your PAN card</mat-label>
          <input matInput formControlName="fullName" autocomplete="name" maxlength="100">
          <mat-error>{{ error(form.controls.fullName) }}</mat-error>
        </mat-form-field>
        <mat-form-field>
          <mat-label>Email</mat-label>
          <input matInput type="email" formControlName="email" autocomplete="username" maxlength="256">
          <mat-error>{{ error(form.controls.email) }}</mat-error>
        </mat-form-field>
        <mat-form-field subscriptSizing="dynamic">
          <mat-label>Password</mat-label>
          <input matInput type="password" formControlName="password" autocomplete="new-password" maxlength="128">
          <mat-hint>10 or more characters with upper and lower case letters, a number and a symbol</mat-hint>
          <mat-error>{{ error(form.controls.password) }}</mat-error>
        </mat-form-field>
        <button matButton="filled" type="submit" [disabled]="busy()">{{ busy() ? 'Creating your account…' : 'Create account' }}</button>
        <p class="muted">Already registered? <a routerLink="/login" [queryParams]="{ returnUrl: returnUrl() }">Sign in</a></p>
      </form>
    </app-auth-layout>
  `,
  styles: `form { width: 100%; } button { height: 44px; }`,
})
export class Register {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  readonly returnUrl = input<string>();

  protected readonly form = inject(NonNullableFormBuilder).group({
    fullName: ['', [Validators.required, personName]],
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required, strongPassword]],
  });
  protected readonly busy = signal(false);
  protected readonly problem = signal('');
  protected readonly error = fieldError;

  protected async submit(): Promise<void> {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.busy()) return;
    this.busy.set(true);
    this.problem.set('');
    try {
      const { fullName, email, password } = this.form.getRawValue();
      await this.auth.register(fullName.trim(), email.trim(), password);
      await this.router.navigateByUrl(this.returnUrl() ?? this.auth.home);
    } catch (error) {
      this.problem.set(applyServerErrors(this.form, error) ?? '');
    } finally {
      this.busy.set(false);
    }
  }
}
