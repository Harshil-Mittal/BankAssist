import { CurrencyPipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButton } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatInput } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatStepperModule } from '@angular/material/stepper';
import { Router, RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { applyServerErrors, errorMessage, fieldError } from '../../core/errors';
import { EMPLOYMENT_TYPES, EmploymentType, KYC_TYPES, KycDocumentType, Product, Profile } from '../../core/models';
import { NotificationService } from '../../core/notification.service';
import { ToastService } from '../../core/toast.service';
import { fileProblem } from '../../core/validators';
import { LabelPipe, label } from '../../shared/label.pipe';
import { maturityValue, monthlyInstalment } from '../../shared/estimate';
import { LoadState } from '../../shared/load-state';
import { PRODUCT_ICONS } from '../../shared/product-grid';

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, LabelPipe, LoadState, MatButton, MatFormFieldModule, MatIcon, MatInput, MatSelectModule, MatStepperModule, ReactiveFormsModule, RouterLink],
  templateUrl: './apply.html',
  styleUrl: './apply.scss',
})
export class Apply {
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);
  private readonly notifications = inject(NotificationService);
  private readonly fb = inject(NonNullableFormBuilder);

  /** The product id from the query string, when the user pressed Apply on a product. */
  readonly product = input<string>();

  protected readonly products = httpResource<Product[]>(() => '/api/v1/products');
  protected readonly profile = httpResource<Profile>(() => '/api/v1/profile/me');

  protected readonly choice = this.fb.control('', Validators.required);
  protected readonly details = this.fb.group({
    requestedAmount: new FormControl<number | null>(null),
    tenureMonths: new FormControl<number | null>(null),
    annualIncome: new FormControl<number | null>(null, [Validators.required, Validators.min(0), Validators.max(10_000_000_000)]),
    employmentType: new FormControl<EmploymentType | null>(null, Validators.required),
    purpose: [''],
  });

  private readonly chosenId = toSignal(this.choice.valueChanges, { initialValue: '' });
  protected readonly chosen = computed(() =>
    this.products.hasValue() ? this.products.value().find((p) => p.id === this.chosenId()) : undefined);
  /** Loans and deposits need an amount and a term. A card can have a preferred limit, and a savings account needs neither. */
  protected readonly needsTerm = computed(() => ['PersonalLoan', 'FixedDeposit'].includes(this.chosen()?.type ?? ''));
  protected readonly asksAmount = computed(() => this.needsTerm() || this.chosen()?.type === 'CreditCard');
  protected readonly amountLabel = computed(() => {
    switch (this.chosen()?.type) {
      case 'CreditCard': return 'Preferred credit limit (optional)';
      case 'FixedDeposit': return 'Deposit amount';
      default: return 'Loan amount';
    }
  });
  private readonly detailValues = toSignal(this.details.valueChanges, { initialValue: this.details.value });
  /** A rough monthly payment or maturity value, shown while the amount and term are valid. */
  protected readonly estimate = computed(() => {
    const product = this.chosen();
    const { requestedAmount: amount, tenureMonths: months } = this.detailValues();
    if (!product || !this.needsTerm() || !amount || !months) return null;
    const { requestedAmount, tenureMonths } = this.details.controls;
    if (requestedAmount.invalid || tenureMonths.invalid) return null;
    return product.type === 'PersonalLoan'
      ? { label: 'Estimated monthly payment', value: monthlyInstalment(amount, product.interestRate, months), rate: product.interestRate }
      : { label: 'Estimated value at maturity', value: maturityValue(amount, product.interestRate, months), rate: product.interestRate };
  });
  protected readonly returnUrl = computed(() => `/app/apply${this.product() ? `?product=${this.product()}` : ''}`);

  // Files stay in the browser until the application exists, so an abandoned form leaves nothing on the server.
  protected readonly files = signal<Partial<Record<KycDocumentType, File>>>({});
  protected readonly fileErrors = signal<Partial<Record<KycDocumentType, string>>>({});

  protected readonly busy = signal(false);
  protected readonly problem = signal('');
  protected readonly error = fieldError;
  protected readonly icons = PRODUCT_ICONS;
  protected readonly kycTypes = KYC_TYPES;
  protected readonly employmentTypes = EMPLOYMENT_TYPES;

  constructor() {
    effect(() => {
      const wanted = this.product();
      if (this.products.hasValue() && this.products.value().some((p) => p.id === wanted)) this.choice.setValue(wanted!);
    });
    effect(() => {
      const product = this.chosen();
      const { requestedAmount: amount, tenureMonths: tenure } = this.details.controls;
      const limits = [Validators.min(product?.minAmount ?? 1), Validators.max(product?.maxAmount ?? 1_000_000_000)];
      amount.setValidators(this.needsTerm() ? [Validators.required, ...limits] : this.asksAmount() ? limits : []);
      tenure.setValidators(this.needsTerm() ? [Validators.required, Validators.min(1), Validators.max(360), wholeNumber] : []);
      // A value typed for another product must not be sent unseen.
      if (!this.asksAmount()) amount.setValue(null);
      if (!this.needsTerm()) tenure.setValue(null);
      amount.updateValueAndValidity();
      tenure.updateValueAndValidity();
    });
  }

  protected pick(type: KycDocumentType, event: Event): void {
    const field = event.target as HTMLInputElement;
    const file = field.files?.[0];
    field.value = ''; // Lets the user choose the same file again.
    if (!file) return;
    const problem = fileProblem(file);
    this.fileErrors.update((errors) => ({ ...errors, [type]: problem ?? undefined }));
    if (!problem) this.files.update((files) => ({ ...files, [type]: file }));
  }

  protected drop(type: KycDocumentType): void {
    this.files.update((files) => ({ ...files, [type]: undefined }));
  }

  protected async submit(): Promise<void> {
    const product = this.chosen();
    if (!product || this.details.invalid || this.busy()) return;
    this.busy.set(true);
    this.problem.set('');
    try {
      const value = this.details.getRawValue();
      const application = await this.api.createApplication({
        productId: product.id, requestedAmount: value.requestedAmount, tenureMonths: value.tenureMonths,
        annualIncome: value.annualIncome!, employmentType: value.employmentType!, purpose: value.purpose.trim() || null,
      });

      // The application now exists, so a failed upload is reported and can be repeated on its page.
      const failed: string[] = [];
      for (const type of KYC_TYPES) {
        const file = this.files()[type];
        if (!file) continue;
        try {
          await this.api.uploadDocument(application.id, type, file);
        } catch (error) {
          failed.push(`${label(type)}: ${errorMessage(error)}`);
        }
      }
      this.notifications.refresh();
      if (failed.length) this.toast.error(`Application submitted, but a document was not uploaded. ${failed.join(' ')}`);
      else this.toast.show('Application submitted.');
      await this.router.navigate(['/app/applications', application.id], { replaceUrl: true });
    } catch (error) {
      this.problem.set(applyServerErrors(this.details, error) ?? 'Go back to Details and check the marked fields.');
    } finally {
      this.busy.set(false);
    }
  }
}

const wholeNumber = (control: { value: number | null }) =>
  control.value === null || Number.isInteger(control.value) ? null : { message: 'Enter a whole number of months.' };
