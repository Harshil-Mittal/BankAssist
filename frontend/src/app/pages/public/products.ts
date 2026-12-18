import { ChangeDetectionStrategy, Component } from '@angular/core';
import { ProductGrid } from '../../shared/product-grid';

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ProductGrid],
  template: `
    <div class="page">
      <div><h1>Products</h1><p class="muted">Compare what we offer, then apply online in a few minutes.</p></div>
      <app-product-grid />
    </div>
  `,
})
export class Products {}
