import { CurrencyPipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { AuthService } from '../core/auth.service';
import { Product, ProductType } from '../core/models';
import { Empty } from './empty';
import { Estimate } from './estimate';
import { LabelPipe } from './label.pipe';
import { LoadState } from './load-state';

export const PRODUCT_ICONS: Record<ProductType, string> = {
  SavingsAccount: 'savings', CreditCard: 'credit_card', PersonalLoan: 'payments', FixedDeposit: 'lock_clock',
};

/** The products on offer, with a way to apply for each. */
@Component({
  selector: 'app-product-grid',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, Empty, Estimate, LabelPipe, LoadState, MatButton, MatIcon, RouterLink],
  template: `
    <app-load-state [of]="products" />
    @if (products.hasValue()) {
      <div class="grid">
        @for (product of products.value(); track product.id) {
          <article>
            <div class="kind"><mat-icon>{{ icons[product.type] }}</mat-icon>{{ product.type | label }}</div>
            <h3>{{ product.name }}</h3>
            <p class="desc">{{ product.description }}</p>
            <dl>
              <div><dt>{{ product.type === 'CreditCard' ? 'Interest on dues' : 'Interest' }}</dt><dd>{{ product.interestRate }}% a year</dd></div>
              @if (product.maxAmount) {
                <div><dt>Amount</dt><dd>{{ product.minAmount ?? 0 | currency: 'INR' : 'symbol' : '1.0-0' }} to {{ product.maxAmount | currency: 'INR' : 'symbol' : '1.0-0' }}</dd></div>
              }
              <div><dt>Eligibility</dt><dd class="who">{{ product.eligibility }}</dd></div>
            </dl>
            @if (product.type === 'PersonalLoan' || product.type === 'FixedDeposit') {
              <button type="button" class="calc" [attr.aria-expanded]="open() === product.id" (click)="toggle(product.id)">
                <mat-icon>calculate</mat-icon>{{ product.type === 'PersonalLoan' ? 'EMI calculator' : 'Returns calculator' }}
                <mat-icon class="chev">{{ open() === product.id ? 'expand_less' : 'expand_more' }}</mat-icon>
              </button>
              @if (open() === product.id) { <app-estimate [product]="product" /> }
            }
            @if (!auth.role() || auth.role() === 'Customer') {
              <a matButton="outlined" routerLink="/app/apply" [queryParams]="{ product: product.id }" [attr.aria-label]="'Apply for ' + product.name">Apply</a>
            }
          </article>
        } @empty { <app-empty icon="storefront" title="No products right now">Please check back soon.</app-empty> }
      </div>
    }
  `,
  styles: `
    .grid { display: grid; gap: 16px; grid-template-columns: repeat(auto-fill, minmax(250px, 1fr)); }
    article { background: var(--surface); border: 1px solid var(--line); border-radius: var(--radius); display: flex; flex-direction: column; gap: 10px; padding: 18px 20px 20px; }
    .kind { display: flex; align-items: center; gap: 8px; font-size: .8rem; font-weight: 600; color: var(--muted); }
    mat-icon { font-size: 20px; width: 20px; height: 20px; color: var(--brand); }
    h3 { font-size: 1.02rem; color: var(--brand); }
    .desc { color: var(--text-2); }
    dl { margin: 2px 0 0; display: grid; gap: 0; border-top: 1px solid var(--line); }
    dl > div { padding: 8px 0; border-bottom: 1px solid var(--line); }
    dt { color: var(--muted); font-size: .78rem; }
    dd { margin: 0; font-weight: 600; font-variant-numeric: tabular-nums; }
    dd.who { font-weight: 400; font-size: .85rem; }
    a { margin-top: auto; }
    .calc { display: flex; align-items: center; gap: 6px; padding: 4px 0; border: 0; background: none; color: var(--brand); font: inherit; font-size: .88rem; font-weight: 600; cursor: pointer; text-align: left; }
    .calc:hover { text-decoration: underline; }
    .calc mat-icon { font-size: 18px; width: 18px; height: 18px; }
    .calc .chev { margin-left: auto; color: var(--muted); }
  `,
})
export class ProductGrid {
  protected readonly auth = inject(AuthService);
  protected readonly icons = PRODUCT_ICONS;
  protected readonly products = httpResource<Product[]>(() => '/api/v1/products');
  protected readonly open = signal<string | null>(null);

  protected toggle(id: string) {
    this.open.update(current => (current === id ? null : id));
  }
}
