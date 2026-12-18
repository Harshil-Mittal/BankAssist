import { CurrencyPipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatTableModule } from '@angular/material/table';
import { firstValueFrom } from 'rxjs';
import { ApiService } from '../../core/api.service';
import { latest } from '../../core/latest';
import { Product } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { Badge } from '../../shared/badge';
import { LabelPipe } from '../../shared/label.pipe';
import { LoadState } from '../../shared/load-state';
import { ask } from '../../shared/prompt-dialog';
import { ProductDialog } from './product-dialog';

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Badge, CurrencyPipe, LabelPipe, LoadState, MatButton, MatTableModule],
  template: `
    <div class="page">
      <div class="row"><h1>Products</h1><span class="spacer"></span><button matButton="filled" type="button" (click)="edit(null)">Add product</button></div>
      <app-load-state [of]="resource" />
      @if (data(); as products) {
        <div class="panel flush"><div class="table-wrap"><table mat-table [dataSource]="products">
          <ng-container matColumnDef="name"><th mat-header-cell *matHeaderCellDef>Product</th><td mat-cell *matCellDef="let item"><strong>{{ item.name }}</strong><div class="muted small">{{ item.type | label }}</div></td></ng-container>
          <ng-container matColumnDef="rate"><th mat-header-cell *matHeaderCellDef>Rate</th><td mat-cell *matCellDef="let item" class="mono">{{ item.interestRate }}%</td></ng-container>
          <ng-container matColumnDef="amount"><th mat-header-cell *matHeaderCellDef>Amount</th>
            <td mat-cell *matCellDef="let item" class="mono">@if (item.minAmount !== null || item.maxAmount !== null) { {{ item.minAmount ?? 0 | currency: 'INR' : 'symbol' : '1.0-0' }}@if (item.maxAmount !== null) { to {{ item.maxAmount | currency: 'INR' : 'symbol' : '1.0-0' }}} @else { or more} } @else { No limits }</td></ng-container>
          <ng-container matColumnDef="status"><th mat-header-cell *matHeaderCellDef>Status</th><td mat-cell *matCellDef="let item"><app-badge [value]="item.isActive ? 'Active' : 'Inactive'" /></td></ng-container>
          <ng-container matColumnDef="actions"><th mat-header-cell *matHeaderCellDef><span class="visually-hidden">Actions</span></th>
            <td mat-cell *matCellDef="let item" class="actions"><button matButton type="button" (click)="edit(item)" [attr.aria-label]="'Edit ' + item.name">Edit</button>
              <button matButton type="button" (click)="remove(item)" [attr.aria-label]="'Delete ' + item.name">Delete</button></td></ng-container>
          <tr mat-header-row *matHeaderRowDef="columns"></tr><tr mat-row *matRowDef="let row; columns: columns"></tr>
        </table></div></div>
      }
    </div>
  `,
  styles: `.actions { white-space: nowrap; text-align: right; }`,
})
export class ManageProducts {
  private readonly api = inject(ApiService);
  private readonly dialog = inject(MatDialog);
  private readonly toast = inject(ToastService);

  protected readonly columns = ['name', 'rate', 'amount', 'status', 'actions'];
  protected readonly resource = httpResource<Product[]>(() => '/api/v1/products');
  protected readonly data = latest(this.resource);

  protected async edit(product: Product | null): Promise<void> {
    const saved = await firstValueFrom(this.dialog.open(ProductDialog, { data: product, width: '620px' }).afterClosed());
    if (!saved) return;
    this.toast.show('Product saved.');
    this.resource.reload();
  }

  protected async remove(product: Product): Promise<void> {
    const answer = await ask(this.dialog, {
      title: `Delete ${product.name}?`, message: 'This cannot be undone. A product that has applications can only be made inactive.', confirm: 'Delete product',
    });
    if (answer === null) return;
    try {
      await this.api.deleteProduct(product.id);
      this.toast.show('Product deleted.');
      this.resource.reload();
    } catch (error) {
      this.toast.error(error);
    }
  }
}
