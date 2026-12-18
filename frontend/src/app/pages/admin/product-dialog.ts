import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { AbstractControl, FormControl, NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButton } from '@angular/material/button';
import { MatCheckbox } from '@angular/material/checkbox';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { ApiService } from '../../core/api.service';
import { applyServerErrors, fieldError } from '../../core/errors';
import { PRODUCT_TYPES, Product, ProductType } from '../../core/models';
import { notBlank } from '../../core/validators';
import { LabelPipe } from '../../shared/label.pipe';

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [LabelPipe, MatButton, MatCheckbox, MatDialogModule, MatFormFieldModule, MatInput, MatSelectModule, ReactiveFormsModule],
  template: `
    <h2 mat-dialog-title>{{ product ? 'Edit product' : 'Add product' }}</h2>
    <form [formGroup]="form" (ngSubmit)="save()">
      <mat-dialog-content>
        @if (problem()) { <div class="notice bad" role="alert">{{ problem() }}</div> }
        <div class="form-grid top">
          <mat-form-field><mat-label>Name</mat-label><input matInput formControlName="name" maxlength="100"><mat-error>{{ error(form.controls.name) }}</mat-error></mat-form-field>
          <mat-form-field><mat-label>Type</mat-label><mat-select formControlName="type">@for (t of types; track t) { <mat-option [value]="t">{{ t | label }}</mat-option> }</mat-select></mat-form-field>
          <mat-form-field class="full"><mat-label>Description</mat-label><textarea matInput rows="3" formControlName="description" maxlength="1000"></textarea><mat-error>{{ error(form.controls.description) }}</mat-error></mat-form-field>
          <mat-form-field class="full"><mat-label>Eligibility</mat-label><textarea matInput rows="2" formControlName="eligibility" maxlength="500"></textarea><mat-error>{{ error(form.controls.eligibility) }}</mat-error></mat-form-field>
          <mat-form-field class="full"><mat-label>Interest rate, % a year</mat-label><input matInput type="number" step="0.01" formControlName="interestRate"><mat-error>{{ error(form.controls.interestRate) }}</mat-error></mat-form-field>
          <mat-form-field><mat-label>Minimum amount (optional)</mat-label><input matInput type="number" formControlName="minAmount"><mat-error>{{ error(form.controls.minAmount) }}</mat-error></mat-form-field>
          <mat-form-field><mat-label>Maximum amount (optional)</mat-label><input matInput type="number" formControlName="maxAmount"><mat-error>{{ error(form.controls.maxAmount) }}</mat-error></mat-form-field>
          <mat-checkbox class="full" formControlName="isActive">Open for applications</mat-checkbox>
        </div>
      </mat-dialog-content>
      <mat-dialog-actions align="end"><button matButton type="button" mat-dialog-close>Cancel</button>
        <button matButton="filled" type="submit" [disabled]="busy()">{{ busy() ? 'Saving…' : 'Save product' }}</button></mat-dialog-actions>
    </form>
  `,
  styles: `.top { padding-top: 8px; }`,
})
export class ProductDialog {
  private readonly api = inject(ApiService);
  private readonly ref = inject(MatDialogRef);
  protected readonly product = inject<Product | null>(MAT_DIALOG_DATA);
  protected readonly types = PRODUCT_TYPES;
  protected readonly error = fieldError;
  protected readonly busy = signal(false);
  protected readonly problem = signal('');

  protected readonly form = inject(NonNullableFormBuilder).group({
    name: [this.product?.name ?? '', notBlank],
    type: [this.product?.type ?? ('SavingsAccount' as ProductType), Validators.required],
    description: [this.product?.description ?? '', notBlank],
    eligibility: [this.product?.eligibility ?? '', notBlank],
    interestRate: new FormControl<number | null>(this.product?.interestRate ?? null, [Validators.required, Validators.min(0), Validators.max(60)]),
    minAmount: new FormControl<number | null>(this.product?.minAmount ?? null, [Validators.min(0), Validators.max(1_000_000_000)]),
    maxAmount: new FormControl<number | null>(this.product?.maxAmount ?? null, [Validators.min(1), Validators.max(1_000_000_000), notBelowMinimum]),
    isActive: [this.product?.isActive ?? true],
  });

  constructor() {
    this.form.controls.minAmount.valueChanges.subscribe(() => this.form.controls.maxAmount.updateValueAndValidity());
  }

  protected async save(): Promise<void> {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.busy()) return;
    this.busy.set(true);
    this.problem.set('');
    try {
      const value = this.form.getRawValue();
      const request = { ...value, interestRate: value.interestRate! };
      await (this.product ? this.api.updateProduct(this.product.id, request) : this.api.createProduct(request));
      this.ref.close(true);
    } catch (error) {
      this.problem.set(applyServerErrors(this.form, error) ?? '');
    } finally {
      this.busy.set(false);
    }
  }
}

function notBelowMinimum(control: AbstractControl<number | null>) {
  const minimum = control.parent?.get('minAmount')?.value as number | null | undefined;
  return control.value != null && minimum != null && control.value < minimum ? { message: 'This must not be below the minimum.' } : null;
}
