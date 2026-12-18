import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, ElementRef, computed, effect, inject, input, signal, viewChild } from '@angular/core';
import { FormControl, NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatInput } from '@angular/material/input';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { errorMessage, fieldError } from '../../core/errors';
import { matches } from '../../core/validators';
import { AuthLayout } from '../../shared/auth-layout';

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AuthLayout, MatButtonModule, MatFormFieldModule, MatIcon, MatInput, ReactiveFormsModule, RouterLink],
  template: `
    <app-auth-layout lead="Online banking">
      @if (!codeSent()) {
        <form class="stack" [formGroup]="form" (ngSubmit)="submit()">
          <h1>Sign in</h1>
          @if (problem()) { <div class="notice bad" role="alert">{{ problem() }}</div> }
          @if (reset()) { <div class="notice good" role="status">Your password has been changed. Sign in with the new one.</div> }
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
          <a class="forgot" routerLink="/forgot-password" [queryParams]="{ email: form.controls.email.value || null }">Forgot your password?</a>
          <button matButton="filled" type="submit" [disabled]="busy()">{{ busy() ? 'Signing in…' : 'Sign in' }}</button>
          <p class="muted">New to BankAssist? <a routerLink="/register" [queryParams]="{ returnUrl: returnUrl() }">Open an account</a></p>
        </form>
        @if (demoOn()) {
          <section class="demo" aria-labelledby="demo-title">
            <p class="divider" id="demo-title"><span>Or try a demo account</span></p>
            <div class="demo-buttons">
              @for (account of demoAccounts; track account.role) {
                <button matButton="outlined" type="button" (click)="demo(account.role)" [disabled]="busy()">
                  <mat-icon>{{ account.icon }}</mat-icon>{{ account.label }}</button>
              }
            </div>
          </section>
        }
      } @else {
        <form class="stack" novalidate (submit)="$event.preventDefault(); verify()">
          <h1>Check your email</h1>
          <p class="muted">We sent a 6-digit code to <strong>{{ form.controls.email.value }}</strong>. Enter it to finish signing in.</p>
          @if (problem()) { <div class="notice bad" role="alert">{{ problem() }}</div> }
          <mat-form-field>
            <mat-label>Sign-in code</mat-label>
            <input matInput class="code" [formControl]="code" autocomplete="one-time-code" inputmode="numeric" maxlength="6" #codeInput>
            <mat-error>{{ error(code) }}</mat-error>
          </mat-form-field>
          <button matButton="filled" type="submit" [disabled]="busy()">{{ busy() ? 'Checking…' : 'Verify and sign in' }}</button>
          <div class="row">
            <button matButton type="button" (click)="resend()" [disabled]="busy()">Send a new code</button>
            <span class="spacer"></span>
            <button matButton type="button" (click)="back()">Use another account</button>
          </div>
        </form>
      }
    </app-auth-layout>
  `,
  styles: `
    form { width: 100%; }
    button[type=submit] { height: 44px; }
    .forgot { justify-self: end; margin-top: -14px; font-size: .9rem; }
    .demo { margin-top: 22px; }
    .divider { display: flex; align-items: center; gap: 12px; margin: 0 0 12px; color: var(--muted); font-size: .85rem; }
    .divider::before, .divider::after { content: ''; flex: 1; border-top: 1px solid var(--line); }
    .demo-buttons { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 8px; }
    .demo-buttons button { height: 40px; }
    @media (max-width: 420px) { .demo-buttons { grid-template-columns: minmax(0, 1fr); } }
    .code { letter-spacing: .4em; font-variant-numeric: tabular-nums; font-size: 1.2rem; }
  `,
})
export class Login {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  /** From the query string: where the user was going. */
  readonly returnUrl = input<string>();
  /** Set by the reset password page after a successful reset. */
  readonly reset = input<string>();

  protected readonly form = inject(NonNullableFormBuilder).group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', Validators.required],
  });
  protected readonly code = new FormControl('', { nonNullable: true, validators: [Validators.required, matches(/^\d{6}$/, 'Enter the 6-digit code.')] });
  protected readonly codeSent = signal(false);
  private readonly codeInput = viewChild<ElementRef<HTMLInputElement>>('codeInput');
  protected readonly busy = signal(false);
  protected readonly problem = signal('');
  protected readonly error = fieldError;

  private readonly demoStatus = httpResource<{ enabled: boolean }>(() => '/api/v1/auth/demo');
  /** Quick demo sign-in, shown only while an admin has it turned on in Settings. */
  protected readonly demoOn = computed(() => this.demoStatus.hasValue() && this.demoStatus.value().enabled);
  protected readonly demoAccounts = [
    { role: 'customer', label: 'Customer', icon: 'person' },
    { role: 'agent', label: 'Agent', icon: 'support_agent' },
    { role: 'admin', label: 'Admin', icon: 'admin_panel_settings' },
  ] as const;

  constructor() {
    effect(() => this.codeInput()?.nativeElement.focus());
  }

  protected async demo(role: 'customer' | 'agent' | 'admin'): Promise<void> {
    if (this.busy()) return;
    this.busy.set(true);
    this.problem.set('');
    try {
      await this.auth.demoLogin(role);
      await this.router.navigateByUrl(this.returnUrl() ?? this.auth.home);
    } catch (error) {
      this.problem.set(errorMessage(error));
    } finally {
      this.busy.set(false);
    }
  }

  protected async submit(): Promise<void> {
    this.form.markAllAsTouched();
    if (this.form.valid) await this.signIn();
  }

  protected async verify(): Promise<void> {
    this.code.markAsTouched();
    if (this.code.valid) await this.signIn(this.code.value);
  }

  protected async resend(): Promise<void> {
    this.code.reset();
    await this.signIn();
  }

  protected back(): void {
    this.codeSent.set(false);
    this.code.reset();
    this.form.controls.password.reset();
    this.problem.set('');
  }

  private async signIn(code?: string): Promise<void> {
    if (this.busy()) return;
    this.busy.set(true);
    this.problem.set('');
    try {
      const { email, password } = this.form.getRawValue();
      if (!(await this.auth.login(email.trim(), password, code))) {
        this.codeSent.set(true);
        return;
      }
      // The router only opens pages of this app, so a crafted returnUrl cannot lead to another site.
      await this.router.navigateByUrl(this.returnUrl() ?? this.auth.home);
    } catch (error) {
      this.problem.set(errorMessage(error));
    } finally {
      this.busy.set(false);
    }
  }
}
