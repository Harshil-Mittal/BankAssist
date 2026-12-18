import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, effect, inject, input, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButton } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { Router } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { applyServerErrors, fieldError } from '../../core/errors';
import { Profile } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { adult, matches, notBlank, personName } from '../../core/validators';
import { LoadState } from '../../shared/load-state';

const PAN = matches(/^[A-Za-z]{5}\d{4}[A-Za-z]$/, 'Enter a valid PAN, for example ABCDE1234F.');

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [LoadState, MatButton, MatFormFieldModule, MatInput, ReactiveFormsModule],
  template: `
    <div class="page narrow">
      <div><h1>Profile</h1><p class="muted">We use these details for every application you make.</p></div>
      <app-load-state [of]="profile" />
      @if (profile.hasValue()) {
        <form class="panel stack" [formGroup]="form" (ngSubmit)="save()">
          @if (problem()) { <div class="notice bad" role="alert">{{ problem() }}</div> }
          <div class="form-grid">
            <mat-form-field class="full"><mat-label>Full name</mat-label>
              <input matInput formControlName="fullName" autocomplete="name" maxlength="100"><mat-error>{{ error(form.controls.fullName) }}</mat-error></mat-form-field>
            <mat-form-field><mat-label>Date of birth</mat-label>
              <input matInput type="date" formControlName="dateOfBirth" autocomplete="bday"><mat-error>{{ error(form.controls.dateOfBirth) }}</mat-error></mat-form-field>
            <mat-form-field><mat-label>Mobile number</mat-label>
              <input matInput type="tel" formControlName="phone" autocomplete="tel-national" maxlength="13"><mat-error>{{ error(form.controls.phone) }}</mat-error></mat-form-field>
            <mat-form-field class="full hinted" subscriptSizing="dynamic"><mat-label>PAN</mat-label>
              <input matInput class="pan" formControlName="pan" autocomplete="off" maxlength="10" [placeholder]="profile.value().panMasked ?? 'ABCDE1234F'">
              <mat-hint>{{ profile.value().panMasked ? 'We have ' + profile.value().panMasked + '. Enter a PAN only to replace it.' : 'Only a masked version is stored.' }}</mat-hint>
              <mat-error>{{ error(form.controls.pan) }}</mat-error></mat-form-field>
            <mat-form-field class="full"><mat-label>Address</mat-label>
              <input matInput formControlName="addressLine" autocomplete="street-address" maxlength="200"><mat-error>{{ error(form.controls.addressLine) }}</mat-error></mat-form-field>
            <mat-form-field><mat-label>City</mat-label>
              <input matInput formControlName="city" autocomplete="address-level2" maxlength="80"><mat-error>{{ error(form.controls.city) }}</mat-error></mat-form-field>
            <mat-form-field><mat-label>State</mat-label>
              <input matInput formControlName="state" autocomplete="address-level1" maxlength="80"><mat-error>{{ error(form.controls.state) }}</mat-error></mat-form-field>
            <mat-form-field><mat-label>PIN code</mat-label>
              <input matInput formControlName="postalCode" autocomplete="postal-code" inputmode="numeric" maxlength="6"><mat-error>{{ error(form.controls.postalCode) }}</mat-error></mat-form-field>
          </div>
          <div class="row end"><button matButton="filled" type="submit" [disabled]="busy()">{{ busy() ? 'Saving…' : 'Save profile' }}</button></div>
        </form>
      }
    </div>
  `,
  styles: `.pan:not(:placeholder-shown) { text-transform: uppercase; } .hinted { margin-bottom: 12px; }`,
})
export class ProfilePage {
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);
  readonly returnUrl = input<string>();

  protected readonly profile = httpResource<Profile>(() => '/api/v1/profile/me');
  protected readonly form = inject(NonNullableFormBuilder).group({
    fullName: ['', [Validators.required, personName]],
    dateOfBirth: ['', [Validators.required, adult]],
    phone: ['', [Validators.required, matches(/^(\+91)?[6-9]\d{9}$/, 'Enter a valid 10-digit Indian mobile number.')]],
    pan: ['', PAN],
    addressLine: ['', notBlank],
    city: ['', notBlank],
    state: ['', notBlank],
    postalCode: ['', [Validators.required, matches(/^[1-9]\d{5}$/, 'Enter a valid 6-digit PIN code.')]],
  });
  protected readonly busy = signal(false);
  protected readonly problem = signal('');
  protected readonly error = fieldError;

  constructor() {
    effect(() => {
      if (this.profile.hasValue()) this.fill(this.profile.value());
    });
  }

  protected async save(): Promise<void> {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.busy()) return;
    this.busy.set(true);
    this.problem.set('');
    try {
      const value = this.form.getRawValue();
      this.profile.set(await this.api.updateProfile({ ...value, pan: value.pan.toUpperCase() || null }));
      this.toast.show('Profile saved.');
      const next = this.returnUrl();
      if (next) await this.router.navigateByUrl(next);
    } catch (error) {
      this.problem.set(applyServerErrors(this.form, error) ?? '');
    } finally {
      this.busy.set(false);
    }
  }

  private fill(profile: Profile): void {
    const pan = this.form.controls.pan;
    // Required only until we have one.
    pan.setValidators(profile.panMasked ? [PAN] : [Validators.required, PAN]);
    this.form.reset({
      fullName: profile.fullName, dateOfBirth: profile.dateOfBirth ?? '', phone: profile.phone ?? '', pan: '',
      addressLine: profile.addressLine ?? '', city: profile.city ?? '', state: profile.state ?? '', postalCode: profile.postalCode ?? '',
    });
  }
}
