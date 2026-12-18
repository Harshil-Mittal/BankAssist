import { ChangeDetectionStrategy, Component, OnInit, inject, input, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { errorMessage, fieldError } from '../../core/errors';
import { AuthLayout } from '../../shared/auth-layout';

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AuthLayout, MatButtonModule, MatFormFieldModule, MatInput, ReactiveFormsModule, RouterLink],
  template: `
    <app-auth-layout lead="Online banking">
      @if (!sentTo()) {
        <form class="stack" [formGroup]="form" (ngSubmit)="submit()">
          <h1>Reset your password</h1>
          <p class="muted">Enter the email you registered with. We will send you a link to choose a new password.</p>
          @if (problem()) { <div class="notice bad" role="alert">{{ problem() }}</div> }
          <mat-form-field>
            <mat-label>Email</mat-label>
            <input matInput type="email" formControlName="email" autocomplete="username" maxlength="256">
            <mat-error>{{ error(form.controls.email) }}</mat-error>
          </mat-form-field>
          <button matButton="filled" type="submit" [disabled]="busy()">{{ busy() ? 'Sending…' : 'Send reset link' }}</button>
          <p class="muted">Remembered it? <a routerLink="/login">Sign in</a></p>
        </form>
      } @else {
        <div class="stack" role="status">
          <h1>Check your email</h1>
          <p>If <strong>{{ sentTo() }}</strong> belongs to a BankAssist account, a reset link is on its way. It works once, for one hour.</p>
          <p class="muted">Nothing after a few minutes? Check your spam folder, or make sure you used the email you registered with.</p>
          <a matButton="outlined" routerLink="/login">Back to sign in</a>
        </div>
      }
    </app-auth-layout>
  `,
  styles: `form, div { width: 100%; } button, a[matButton] { height: 44px; }`,
})
export class ForgotPassword implements OnInit {
  private readonly api = inject(ApiService);
  /** From the query string, so the address typed on the sign-in page carries over. */
  readonly email = input<string>();

  protected readonly form = inject(NonNullableFormBuilder).group({ email: ['', [Validators.required, Validators.email]] });
  protected readonly busy = signal(false);
  protected readonly problem = signal('');
  protected readonly sentTo = signal('');
  protected readonly error = fieldError;

  ngOnInit(): void {
    if (this.email()) this.form.controls.email.setValue(this.email()!);
  }

  protected async submit(): Promise<void> {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.busy()) return;
    this.busy.set(true);
    this.problem.set('');
    try {
      const email = this.form.controls.email.value.trim();
      await this.api.forgotPassword(email);
      this.sentTo.set(email);
    } catch (error) {
      this.problem.set(errorMessage(error));
    } finally {
      this.busy.set(false);
    }
  }
}
