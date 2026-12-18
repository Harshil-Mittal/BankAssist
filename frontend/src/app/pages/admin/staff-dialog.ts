import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButton } from '@angular/material/button';
import { MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { ApiService } from '../../core/api.service';
import { applyServerErrors, fieldError } from '../../core/errors';
import { Role } from '../../core/models';
import { personName, strongPassword } from '../../core/validators';

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MatButton, MatDialogModule, MatFormFieldModule, MatInput, MatSelectModule, ReactiveFormsModule],
  template: `
    <h2 mat-dialog-title>Add staff member</h2>
    <form [formGroup]="form" (ngSubmit)="save()">
      <mat-dialog-content>
        @if (problem()) { <div class="notice bad" role="alert">{{ problem() }}</div> }
        <div class="fields">
          <mat-form-field><mat-label>Full name</mat-label><input matInput formControlName="fullName" maxlength="100" autocomplete="off"><mat-error>{{ error(form.controls.fullName) }}</mat-error></mat-form-field>
          <mat-form-field><mat-label>Email</mat-label><input matInput type="email" formControlName="email" maxlength="256" autocomplete="off"><mat-error>{{ error(form.controls.email) }}</mat-error></mat-form-field>
          <mat-form-field><mat-label>Role</mat-label><mat-select formControlName="role"><mat-option value="Agent">Agent</mat-option><mat-option value="Admin">Admin</mat-option></mat-select></mat-form-field>
          <mat-form-field subscriptSizing="dynamic"><mat-label>First password</mat-label><input matInput type="password" formControlName="password" maxlength="128" autocomplete="new-password">
            <mat-hint>10 or more characters with upper and lower case letters, a number and a symbol</mat-hint><mat-error>{{ error(form.controls.password) }}</mat-error></mat-form-field>
        </div>
      </mat-dialog-content>
      <mat-dialog-actions align="end"><button matButton type="button" mat-dialog-close>Cancel</button>
        <button matButton="filled" type="submit" [disabled]="busy()">{{ busy() ? 'Adding…' : 'Add staff member' }}</button></mat-dialog-actions>
    </form>
  `,
  styles: `.fields { display: grid; gap: 4px; padding-top: 8px; }`,
})
export class StaffDialog {
  private readonly api = inject(ApiService);
  private readonly ref = inject(MatDialogRef);
  protected readonly form = inject(NonNullableFormBuilder).group({
    fullName: ['', [Validators.required, personName]],
    email: ['', [Validators.required, Validators.email]],
    role: ['Agent' as Role, Validators.required],
    password: ['', [Validators.required, strongPassword]],
  });
  protected readonly busy = signal(false);
  protected readonly problem = signal('');
  protected readonly error = fieldError;

  protected async save(): Promise<void> {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.busy()) return;
    this.busy.set(true);
    this.problem.set('');
    try {
      await this.api.createStaff(this.form.getRawValue());
      this.ref.close(true);
    } catch (error) {
      this.problem.set(applyServerErrors(this.form, error) ?? '');
    } finally {
      this.busy.set(false);
    }
  }
}
