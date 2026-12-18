import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input, linkedSignal, signal } from '@angular/core';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { Product } from '../core/models';

/** Monthly instalment for a loan, by the usual reducing-balance formula. */
export function monthlyInstalment(principal: number, annualRate: number, months: number): number {
  if (principal <= 0 || months <= 0) return 0;
  const r = annualRate / 12 / 100;
  if (r === 0) return principal / months;
  const growth = Math.pow(1 + r, months);
  return (principal * r * growth) / (growth - 1);
}

/** What a deposit grows to, compounded every quarter as banks in India usually do. */
export function maturityValue(principal: number, annualRate: number, months: number): number {
  if (principal <= 0 || months <= 0) return 0;
  return principal * Math.pow(1 + annualRate / 400, (months / 12) * 4);
}

/** A small "what would I pay / get" calculator for loans and deposits. */
@Component({
  selector: 'app-estimate',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, MatFormFieldModule, MatInput],
  template: `
    <div class="fields">
      <mat-form-field subscriptSizing="dynamic">
        <mat-label>Amount (₹)</mat-label>
        <input matInput type="number" inputmode="numeric" [min]="min()" [max]="max()" step="1000"
          [value]="amount()" (input)="amount.set(+$any($event.target).value)">
      </mat-form-field>
      <mat-form-field subscriptSizing="dynamic">
        <mat-label>Months</mat-label>
        <input matInput type="number" inputmode="numeric" min="1" max="360"
          [value]="months()" (input)="months.set(+$any($event.target).value)">
      </mat-form-field>
    </div>
    @if (problem(); as problem) {
      <p class="note">{{ problem }}</p>
    } @else if (loan()) {
      <p class="result" aria-live="polite">
        <span>{{ result() | currency: 'INR' : 'symbol' : '1.0-0' }}</span> a month
        <small>{{ total() | currency: 'INR' : 'symbol' : '1.0-0' }} in all, of which {{ total() - amount() | currency: 'INR' : 'symbol' : '1.0-0' }} is interest</small>
      </p>
    } @else {
      <p class="result" aria-live="polite">
        <span>{{ result() | currency: 'INR' : 'symbol' : '1.0-0' }}</span> at maturity
        <small>{{ result() - amount() | currency: 'INR' : 'symbol' : '1.0-0' }} earned, compounded quarterly</small>
      </p>
    }
    <p class="fine">An estimate only. The final rate and terms are confirmed when we review your application.</p>
  `,
  styles: `
    :host { display: grid; gap: 8px; padding: 12px; border-radius: 8px; background: var(--surface-2); border: 1px solid var(--line); }
    .fields { display: grid; grid-template-columns: 3fr 2fr; gap: 8px; }
    mat-form-field { width: 100%; }
    .result { margin: 0; color: var(--text-2); }
    .result span { display: inline-block; font-size: 1.3rem; font-weight: 700; color: var(--text); font-variant-numeric: tabular-nums; }
    .result small { display: block; color: var(--muted); font-size: .8rem; }
    .note { margin: 0; color: var(--bad); font-size: .85rem; }
    .fine { margin: 0; color: var(--muted); font-size: .72rem; }
  `,
})
export class Estimate {
  readonly product = input.required<Product>();

  protected readonly loan = computed(() => this.product().type === 'PersonalLoan');
  protected readonly min = computed(() => this.product().minAmount ?? 1000);
  protected readonly max = computed(() => this.product().maxAmount ?? 10_000_000);

  protected readonly amount = linkedSignal(() => {
    const { minAmount, maxAmount } = this.product();
    const middle = ((minAmount ?? 0) + (maxAmount ?? 100_000)) / 2;
    return Math.round(Math.min(Math.max(middle, minAmount ?? 0), 500_000) / 10_000) * 10_000 || 100_000;
  });
  protected readonly months = signal(24);

  protected readonly problem = computed(() => {
    const amount = this.amount(), months = this.months();
    if (!amount || amount < this.min()) return `Enter at least ₹${this.min().toLocaleString('en-IN')}.`;
    if (amount > this.max()) return `The most we offer is ₹${this.max().toLocaleString('en-IN')}.`;
    if (!months || months < 1 || months > 360 || !Number.isInteger(months)) return 'Enter a whole number of months, up to 360.';
    return null;
  });

  protected readonly result = computed(() => {
    const { interestRate } = this.product();
    return this.loan()
      ? monthlyInstalment(this.amount(), interestRate, this.months())
      : maturityValue(this.amount(), interestRate, this.months());
  });
  protected readonly total = computed(() => Math.round(this.result()) * this.months());
}
