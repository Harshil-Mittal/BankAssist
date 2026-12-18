import { DatePipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { MatPaginator } from '@angular/material/paginator';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { firstValueFrom } from 'rxjs';
import { ApiService } from '../../core/api.service';
import { AuthService } from '../../core/auth.service';
import { latest, withoutBlanks } from '../../core/latest';
import { Paged, UserListItem } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { Badge } from '../../shared/badge';
import { Empty } from '../../shared/empty';
import { LoadState } from '../../shared/load-state';
import { ask } from '../../shared/prompt-dialog';
import { StaffDialog } from './staff-dialog';

const START = { page: 1, search: '', role: '' };

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Badge, DatePipe, Empty, LoadState, MatButton, MatFormFieldModule, MatInput, MatPaginator, MatSelectModule, MatTableModule],
  template: `
    <div class="page">
      <div class="row"><h1>Users</h1><span class="spacer"></span><button matButton="filled" type="button" (click)="add()">Add staff member</button></div>
      <div class="panel flush">
        <div class="filters">
          <mat-form-field subscriptSizing="dynamic"><mat-label>Search name or email</mat-label>
            <input matInput type="search" maxlength="100" #box (keydown.enter)="filter({ search: box.value.trim() })" (change)="filter({ search: box.value.trim() })"></mat-form-field>
          <mat-form-field subscriptSizing="dynamic"><mat-label>Role</mat-label>
            <mat-select [value]="query().role" (selectionChange)="filter({ role: $event.value })"><mat-option value="">All</mat-option>
              <mat-option value="Customer">Customer</mat-option><mat-option value="Agent">Agent</mat-option><mat-option value="Admin">Admin</mat-option></mat-select></mat-form-field>
        </div>
        <app-load-state class="pad" [of]="resource" />
        @if (data(); as data) {
          @if (data.totalCount === 0) { <app-empty icon="person_search" title="No users found">Change the filters to see more.</app-empty> } @else {
            <div class="table-wrap"><table mat-table [dataSource]="data.items">
              <ng-container matColumnDef="name"><th mat-header-cell *matHeaderCellDef>Name</th><td mat-cell *matCellDef="let item"><strong>{{ item.fullName }}</strong><div class="muted small">{{ item.email }}</div></td></ng-container>
              <ng-container matColumnDef="role"><th mat-header-cell *matHeaderCellDef>Role</th><td mat-cell *matCellDef="let item">{{ item.role }}</td></ng-container>
              <ng-container matColumnDef="since"><th mat-header-cell *matHeaderCellDef>Since</th><td mat-cell *matCellDef="let item">{{ item.createdAt | date: 'd MMM y' }}</td></ng-container>
              <ng-container matColumnDef="status"><th mat-header-cell *matHeaderCellDef>Status</th><td mat-cell *matCellDef="let item"><app-badge [value]="item.isActive ? 'Active' : 'Inactive'" /></td></ng-container>
              <ng-container matColumnDef="actions"><th mat-header-cell *matHeaderCellDef><span class="visually-hidden">Actions</span></th>
                <td mat-cell *matCellDef="let item" class="actions">@if (item.id !== me()?.id) {
                  <button matButton type="button" (click)="toggle(item)" [attr.aria-label]="(item.isActive ? 'Deactivate ' : 'Activate ') + item.fullName">{{ item.isActive ? 'Deactivate' : 'Activate' }}</button> }</td></ng-container>
              <tr mat-header-row *matHeaderRowDef="columns"></tr><tr mat-row *matRowDef="let row; columns: columns"></tr>
            </table></div>
            <mat-paginator [length]="data.totalCount" [pageIndex]="query().page - 1" [pageSize]="data.pageSize" hidePageSize (page)="filter({ page: $event.pageIndex + 1 })" />
          }
        }
      </div>
    </div>
  `,
  styles: `.pad { padding: 12px 16px 0; } .actions { text-align: right; }`,
})
export class ManageUsers {
  private readonly api = inject(ApiService);
  private readonly dialog = inject(MatDialog);
  private readonly toast = inject(ToastService);
  protected readonly me = inject(AuthService).user;

  protected readonly columns = ['name', 'role', 'since', 'status', 'actions'];
  protected readonly query = signal(START);
  protected readonly resource = httpResource<Paged<UserListItem>>(() => ({ url: '/api/v1/users', params: withoutBlanks(this.query()) }));
  protected readonly data = latest(this.resource);

  protected filter = (change: Partial<typeof START>) => this.query.update((query) => ({ ...query, page: 1, ...change }));

  protected async add(): Promise<void> {
    if (!(await firstValueFrom(this.dialog.open(StaffDialog, { width: '480px' }).afterClosed()))) return;
    this.toast.show('Staff member added.');
    this.resource.reload();
  }

  protected async toggle(user: UserListItem): Promise<void> {
    if (user.isActive) {
      const answer = await ask(this.dialog, { title: `Deactivate ${user.fullName}?`, message: 'They will be signed out and cannot sign in until you activate them again.', confirm: 'Deactivate' });
      if (answer === null) return;
    }
    try {
      await this.api.setUserActive(user.id, !user.isActive);
      this.toast.show(user.isActive ? 'User deactivated.' : 'User activated.');
      this.resource.reload();
    } catch (error) {
      this.toast.error(error);
    }
  }
}
