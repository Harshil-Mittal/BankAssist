import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { errorMessage, fieldError } from '../../core/errors';
import { AuthLayout } from '../../shared/auth-layout';

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AuthLayout, MatButtonModule, MatFormFieldModule, MatInput, ReactiveFormsModule, RouterLink],
  template: `
    <app-auth-layout lead="Online banking">
      <form class="stack" [formGroup]="form" (ngSubmit)="submit()">
        <h1>Sign in</h1>
        @if (problem()) { <div class="notice bad" role="alert">{{ problem() }}</div> }
        <mat-form-field>
          <mat-label>Email</mat-label>
          <input matInput type="email" formControlName="email" autocomplete="username">
          <mat-error>{{ error(form.controls.email) }}</mat-error>
        </mat-form-field>
        <mat-form-field>
          <mat-label>Password</mat-label>
          <input matInput type="password" formControlName="password" autocomplete="current-password">
          <mat-error>{{ error(form.controls.password) }}</mat-error>
        </mat-form-field>
        <button matButton="filled" type="submit" [disabled]="busy()">{{ busy() ? 'Signing in…' : 'Sign in' }}</button>
        <p class="muted">New to BankAssist? <a routerLink="/register" [queryParams]="{ returnUrl: returnUrl() }">Open an account</a></p>
      </form>
    </app-auth-layout>
  `,
  styles: `form { width: 100%; } button { height: 44px; }`,
})
export class Login {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  /** From the query string: where the user was going. */
  readonly returnUrl = input<string>();

  protected readonly form = inject(NonNullableFormBuilder).group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', Validators.required],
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
      const { email, password } = this.form.getRawValue();
      await this.auth.login(email.trim(), password);
      // The router only opens pages of this app, so a crafted returnUrl cannot lead to another site.
      await this.router.navigateByUrl(this.returnUrl() ?? this.auth.home);
    } catch (error) {
      this.problem.set(errorMessage(error));
    } finally {
      this.busy.set(false);
    }
  }
}
