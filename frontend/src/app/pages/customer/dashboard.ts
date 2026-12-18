import { CurrencyPipe, DatePipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { ApplicationListItem, Paged, Profile, TicketListItem } from '../../core/models';
import { Badge } from '../../shared/badge';
import { Empty } from '../../shared/empty';
import { LoadState } from '../../shared/load-state';
import { PRODUCT_ICONS } from '../../shared/product-grid';
import { ProgressSteps } from '../../shared/progress-steps';

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Badge, CurrencyPipe, DatePipe, Empty, LoadState, MatButton, MatIcon, ProgressSteps, RouterLink],
  template: `
    <div class="page">
      <div class="row">
        <h1>Hello, {{ firstName() }}</h1><span class="spacer"></span>
        <a matButton="filled" routerLink="/app/apply">Apply for a product</a>
      </div>

      @if (profile.hasValue() && !profile.value().isComplete) {
        <div class="notice warn">
          <mat-icon>badge</mat-icon>
          <span>First, complete your profile. It takes about two minutes, and then you can apply. <a routerLink="/app/profile">Complete profile</a></span>
        </div>
      }

      <app-load-state [of]="applications" />
      @if (current(); as item) {
        <section class="current" aria-labelledby="current">
          <div class="head">
            <div><p class="label">Latest application</p><h2 id="current">{{ item.productName }}</h2><p class="muted small">{{ item.reference }}, updated {{ item.updatedAt | date: 'd MMM' }}</p></div>
            <div class="right">
              @if (item.requestedAmount !== null) { <div><p class="label">Amount requested</p><p class="amount">{{ item.requestedAmount | currency: 'INR' : 'symbol' : '1.0-0' }}</p></div> }
              <app-badge [value]="item.status" />
            </div>
          </div>
          <div class="track"><app-progress-steps [status]="item.status" /><a matButton="outlined" [routerLink]="['/app/applications', item.id]">See details</a></div>
        </section>
      }

      <div class="split">
        <section class="panel">
          <div class="row"><h2>Your applications</h2><span class="spacer"></span><a routerLink="/app/applications">See all</a></div>
          @if (applications.hasValue()) {
            @for (item of applications.value().items; track item.id) {
              <a class="item" [routerLink]="['/app/applications', item.id]">
                <mat-icon>{{ icons[item.productType] }}</mat-icon>
                <span><strong>{{ item.productName }}</strong><span class="muted small">{{ item.reference }}</span></span>
                <app-badge [value]="item.status" />
              </a>
            } @empty { <app-empty icon="description" title="No applications yet">Choose a product to get started.</app-empty> }
          }
        </section>

        <section class="panel">
          <div class="row"><h2>Support</h2><span class="spacer"></span><a routerLink="/app/tickets/new">New request</a></div>
          <app-load-state [of]="tickets" />
          @if (tickets.hasValue()) {
            @for (item of tickets.value().items; track item.id) {
              <a class="item" [routerLink]="['/app/tickets', item.id]">
                <span><strong>{{ item.subject }}</strong><span class="muted small">{{ item.reference }}</span></span>
                <app-badge [value]="item.status" />
              </a>
            } @empty { <app-empty icon="support_agent" title="No requests">Need help? Send us a message.</app-empty> }
          }
        </section>
      </div>
    </div>
  `,
  styles: `
    .current { border-radius: var(--radius); border: 1px solid var(--line); background: var(--surface); }
    .head { padding: 20px 22px; border-bottom: 1px solid var(--line); display: flex; flex-wrap: wrap; justify-content: space-between; align-items: flex-end; gap: 12px 32px; }
    .label { font-size: .75rem; font-weight: 600; color: var(--muted); text-transform: uppercase; letter-spacing: .05em; }
    .head h2 { font-size: 1.2rem; margin: 2px 0; color: var(--brand); }
    .right { display: flex; align-items: flex-end; gap: 24px; text-align: right; }
    .amount { font-size: 1.35rem; font-weight: 650; font-variant-numeric: tabular-nums; color: var(--brand); }
    .track { padding: 20px 22px; display: grid; grid-template-columns: minmax(0, 1fr) auto; gap: 20px 36px; align-items: center; }
    .item { display: flex; align-items: center; gap: 14px; padding: 12px 0; border-top: 1px solid var(--line); color: inherit; text-decoration: none; }
    .item:hover strong { text-decoration: underline; }
    .item mat-icon { flex: none; width: 36px; height: 36px; line-height: 36px; font-size: 20px; text-align: center; border-radius: 6px; background: var(--chip); color: var(--brand); }
    .item > span { display: grid; min-width: 0; flex: 1; }
    strong { overflow-wrap: anywhere; font-weight: 600; }
    .panel > .row { margin-bottom: 12px; }
    @media (max-width: 600px) { .track { grid-template-columns: minmax(0, 1fr); padding: 18px; } .track a { justify-self: start; } .head { padding: 18px; } .right { text-align: left; } }
  `,
})
export class Dashboard {
  private readonly auth = inject(AuthService);
  protected readonly firstName = computed(() => this.auth.user()?.fullName.split(' ')[0] ?? '');
  protected readonly profile = httpResource<Profile>(() => '/api/v1/profile/me');
  protected readonly applications = httpResource<Paged<ApplicationListItem>>(() => '/api/v1/applications/mine?pageSize=5');
  /** Newest first, so this is the one the customer is most likely to be waiting for. */
  protected readonly current = computed(() => (this.applications.hasValue() ? this.applications.value().items[0] : undefined));
  protected readonly icons = PRODUCT_ICONS;
  protected readonly tickets = httpResource<Paged<TicketListItem>>(() => '/api/v1/tickets/mine?pageSize=4');
}
