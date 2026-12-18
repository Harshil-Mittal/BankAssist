import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormControl, NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButton } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatInput } from '@angular/material/input';
import { MatSlideToggle } from '@angular/material/slide-toggle';
import { ApiService } from '../core/api.service';
import { AuthService } from '../core/auth.service';
import { applyServerErrors, errorMessage, fieldError } from '../core/errors';
import { NotificationPreferences, SecuritySettings } from '../core/models';
import { ToastService } from '../core/toast.service';
import { strongPassword } from '../core/validators';
import { LoadState } from '../shared/load-state';
import { samePasswords } from './public/reset-password';

interface Topic { key: keyof NotificationPreferences; label: string; detail: string; }

const TOPICS: Topic[] = [
  { key: 'applications', label: 'Applications', detail: 'When we receive an application and when its status changes' },
  { key: 'documents', label: 'Documents', detail: 'When a KYC document needs to be uploaded again' },
  { key: 'tickets', label: 'Support', detail: 'Replies to your support requests, and when one is resolved' },
];
const STAFF_TOPICS: Topic[] = [{ key: 'tickets', label: 'Tickets', detail: 'When a customer replies to a ticket assigned to you' }];

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [LoadState, MatButton, MatFormFieldModule, MatIcon, MatInput, MatSlideToggle, ReactiveFormsModule],
  template: `
    <div class="page narrow">
      <div><h1>Account and security</h1><p class="muted">{{ auth.user()?.email }}</p></div>

      <section class="panel stack" aria-labelledby="password-title">
        <div><h2 id="password-title">Password</h2>
          <p class="muted small">Changing it signs you out on every other device.</p></div>
        <form class="stack" [formGroup]="password" (ngSubmit)="changePassword()">
          @if (passwordProblem()) { <div class="notice bad" role="alert">{{ passwordProblem() }}</div> }
          <mat-form-field>
            <mat-label>Current password</mat-label>
            <input matInput type="password" formControlName="currentPassword" autocomplete="current-password" maxlength="128">
            <mat-error>{{ error(password.controls.currentPassword) }}</mat-error>
          </mat-form-field>
          <div class="form-grid">
            <mat-form-field subscriptSizing="dynamic">
              <mat-label>New password</mat-label>
              <input matInput type="password" formControlName="newPassword" autocomplete="new-password" maxlength="128">
              <mat-hint>10+ characters, upper and lower case, a number and a symbol</mat-hint>
              <mat-error>{{ error(password.controls.newPassword) }}</mat-error>
            </mat-form-field>
            <mat-form-field>
              <mat-label>Confirm new password</mat-label>
              <input matInput type="password" formControlName="confirmPassword" autocomplete="new-password" maxlength="128">
              <mat-error>{{ error(password.controls.confirmPassword) }}</mat-error>
            </mat-form-field>
          </div>
          <div class="row end"><button matButton="filled" type="submit" [disabled]="busy() === 'password'">
            {{ busy() === 'password' ? 'Changing…' : 'Change password' }}</button></div>
        </form>
      </section>

      <section class="panel stack" aria-labelledby="two-step-title">
        <div class="row top">
          <div class="grow"><h2 id="two-step-title">Two-step sign-in</h2>
            <p class="muted small">After your password, we email you a 6-digit code. Someone who learns your password still cannot sign in.</p></div>
          @if (security.hasValue()) {
            <span class="state" [class.on]="security.value().twoFactorEnabled">
              <mat-icon>{{ security.value().twoFactorEnabled ? 'verified_user' : 'shield' }}</mat-icon>
              {{ security.value().twoFactorEnabled ? 'On' : 'Off' }}
            </span>
          }
        </div>
        <app-load-state [of]="security" />
        @if (security.hasValue()) {
          @if (!confirming()) {
            <div class="row end">
              <button matButton="outlined" type="button" (click)="confirming.set(true)">
                {{ security.value().twoFactorEnabled ? 'Turn off' : 'Turn on' }}</button>
            </div>
          } @else {
            <form class="row confirm" novalidate (submit)="$event.preventDefault(); toggleTwoFactor(!security.value().twoFactorEnabled)">
              <mat-form-field class="grow">
                <mat-label>Enter your password to confirm</mat-label>
                <input matInput type="password" [formControl]="confirmPassword" autocomplete="current-password" maxlength="128">
                <mat-error>{{ error(confirmPassword) }}</mat-error>
              </mat-form-field>
              <button matButton type="button" (click)="cancelConfirm()">Cancel</button>
              <button matButton="filled" type="submit" [disabled]="busy() === 'two-step'">
                {{ security.value().twoFactorEnabled ? 'Turn off' : 'Turn on' }}</button>
            </form>
          }
        }
      </section>

      <section class="panel stack" aria-labelledby="email-title">
        <div><h2 id="email-title">Email notifications</h2>
          <p class="muted small">You always see notifications in BankAssist. Choose which ones we also email. Security emails, such as sign-in codes, are always sent.</p></div>
        <app-load-state [of]="preferences" />
        @if (preferences.hasValue()) {
          <ul class="topics">
            @for (topic of topics(); track topic.key) {
              <li>
                <div><strong>{{ topic.label }}</strong><span class="muted small">{{ topic.detail }}</span></div>
                <mat-slide-toggle [checked]="preferences.value()[topic.key]" (change)="savePreference(topic.key, $event.checked)"
                  [disabled]="busy() === 'email'" [attr.aria-label]="'Email me about ' + topic.label.toLowerCase()" />
              </li>
            }
          </ul>
        }
      </section>
    </div>
  `,
  styles: `
    .row.top { align-items: flex-start; flex-wrap: nowrap; }
    .grow { flex: 1; }
    .confirm { align-items: baseline; }
    .form-grid { align-items: start; }
    .state { display: inline-flex; align-items: center; gap: 6px; padding: 4px 12px; border-radius: 999px; font-weight: 600; font-size: .9rem;
      background: var(--surface-2); color: var(--text-2); white-space: nowrap;
      &.on { background: var(--good-bg); color: var(--good); }
      mat-icon { font-size: 18px; width: 18px; height: 18px; } }
    .topics { list-style: none; margin: 0; padding: 0; }
    .topics li { display: flex; align-items: center; gap: 16px; padding: 14px 0; border-top: 1px solid var(--line); }
    .topics li > div { flex: 1; display: grid; gap: 2px; }
  `,
})
export class Account {
  private readonly api = inject(ApiService);
  protected readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  protected readonly security = httpResource<SecuritySettings>(() => '/api/v1/auth/security');
  protected readonly preferences = httpResource<NotificationPreferences>(() => '/api/v1/notifications/preferences');
  protected readonly topics = computed(() => (this.auth.role() === 'Customer' ? TOPICS : STAFF_TOPICS));

  protected readonly password = inject(NonNullableFormBuilder).group(
    {
      currentPassword: ['', Validators.required],
      newPassword: ['', [Validators.required, strongPassword]],
      confirmPassword: ['', Validators.required],
    },
    { validators: samePasswords },
  );
  protected readonly confirmPassword = new FormControl('', { nonNullable: true, validators: Validators.required });
  protected readonly confirming = signal(false);
  protected readonly busy = signal<'password' | 'two-step' | 'email' | null>(null);
  protected readonly passwordProblem = signal('');
  protected readonly error = fieldError;

  protected async changePassword(): Promise<void> {
    this.password.markAllAsTouched();
    if (this.password.invalid || this.busy()) return;
    this.busy.set('password');
    this.passwordProblem.set('');
    try {
      const { currentPassword, newPassword } = this.password.getRawValue();
      await this.auth.changePassword(currentPassword, newPassword);
      this.password.reset();
      this.toast.show('Password changed. Your other devices were signed out.');
    } catch (error) {
      this.passwordProblem.set(applyServerErrors(this.password, error) ?? '');
    } finally {
      this.busy.set(null);
    }
  }

  protected async toggleTwoFactor(enabled: boolean): Promise<void> {
    this.confirmPassword.markAsTouched();
    if (this.confirmPassword.invalid || this.busy()) return;
    this.busy.set('two-step');
    try {
      this.security.set(await this.api.setTwoFactor(enabled, this.confirmPassword.value));
      this.cancelConfirm();
      this.toast.show(enabled ? 'Two-step sign-in is on.' : 'Two-step sign-in is off.');
    } catch (error) {
      this.confirmPassword.setErrors({ server: errorMessage(error) });
    } finally {
      this.busy.set(null);
    }
  }

  protected cancelConfirm(): void {
    this.confirming.set(false);
    this.confirmPassword.reset();
  }

  protected async savePreference(key: keyof NotificationPreferences, value: boolean): Promise<void> {
    if (!this.preferences.hasValue()) return;
    this.busy.set('email');
    try {
      this.preferences.set(await this.api.saveNotificationPreferences({ ...this.preferences.value(), [key]: value }));
      this.toast.show(value ? 'We will email you about this.' : 'We will stop emailing you about this.');
    } catch (error) {
      this.toast.error(error);
      this.preferences.reload();
    } finally {
      this.busy.set(null);
    }
  }
}
