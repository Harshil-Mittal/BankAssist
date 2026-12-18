import { DatePipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { MatIcon } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { latest } from '../../core/latest';
import { ApplicationDetail, KYC_TYPES, KycDocument, KycDocumentType } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { fileProblem } from '../../core/validators';
import { ApplicationFacts } from '../../shared/application-facts';
import { Badge } from '../../shared/badge';
import { LabelPipe, label } from '../../shared/label.pipe';
import { LoadState } from '../../shared/load-state';
import { ProgressSteps } from '../../shared/progress-steps';
import { Timeline } from '../../shared/timeline';

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ApplicationFacts, Badge, DatePipe, LabelPipe, LoadState, MatButton, MatFormFieldModule, MatIcon, MatInput, ProgressSteps, RouterLink, Timeline],
  template: `
    <div class="page">
      <a class="back" routerLink="/app/applications">All applications</a>
      <app-load-state [of]="resource" />
      @if (data(); as application) {
        <div class="row"><h1>{{ application.productName }}</h1><app-badge [value]="application.status" /><span class="muted">{{ application.reference }}</span></div>

        <section class="panel" aria-label="Status"><app-progress-steps [status]="application.status" /></section>

        @switch (application.status) {
          @case ('Approved') { <div class="notice good"><mat-icon>check_circle</mat-icon>Your application is approved. We will contact you about the next steps.</div> }
          @case ('Rejected') { <div class="notice bad"><mat-icon>cancel</mat-icon><span>We could not approve this application. {{ application.history.at(-1)?.remarks }}</span></div> }
          @case ('Withdrawn') { <div class="notice"><mat-icon>undo</mat-icon><span>You withdrew this application. You can <a routerLink="/app/apply" [queryParams]="{ product: application.productId }">apply again</a> at any time.</span></div> }
          @default {
            @if (application.missingDocuments.length) {
              <div class="notice warn"><mat-icon>upload_file</mat-icon><span>We still need: {{ missing() }}.</span></div>
            }
          }
        }

        <div class="split">
          <div class="stack">
            <section class="panel">
              <h2>KYC documents</h2>
              @for (row of documents(); track row.type) {
                <div class="doc">
                  <div class="grow">
                    <strong>{{ row.type | label }}</strong>
                    @if (row.document; as doc) {
                      <span class="small muted">{{ doc.fileName }}, uploaded {{ doc.uploadedAt | date: 'd MMM' }}</span>
                      @if (doc.rejectionReason) { <span class="small error">{{ doc.rejectionReason }}</span> }
                    } @else { <span class="small muted">Not uploaded</span> }
                  </div>
                  @if (row.document; as doc) {
                    <app-badge [value]="doc.status" />
                    <button matButton type="button" (click)="view(doc)" [attr.aria-label]="'View ' + (row.type | label)">View</button>
                  }
                  @if (application.acceptsDocuments && row.document?.status !== 'Verified') {
                    <button matButton="outlined" type="button" [disabled]="uploading() !== null" (click)="picker.click()" [attr.aria-label]="'Upload ' + (row.type | label)">
                      {{ uploading() === row.type ? 'Uploading…' : row.document ? 'Replace' : 'Upload' }}</button>
                    <input #picker hidden type="file" accept=".pdf,.jpg,.jpeg,.png" (change)="upload(row.type, $event)">
                  }
                </div>
              }
              @if (application.acceptsDocuments) { <p class="small muted">PDF, JPG or PNG, up to 5 MB each.</p> }
            </section>
            <section class="panel"><h2>What you told us</h2><app-application-facts [of]="application" /></section>
          </div>
          <div class="stack">
            <section class="panel"><h2>Progress</h2><app-timeline [history]="application.history" /></section>
            <section class="panel"><h2>Need help?</h2><p class="muted">Ask about this application and our team will reply here.</p>
              <a matButton="outlined" class="help" routerLink="/app/tickets/new" [queryParams]="{ application: application.id }">Contact support</a></section>
            @if (application.canWithdraw) {
              <section class="panel">
                <h2>Changed your mind?</h2>
                @if (!confirming()) {
                  <p class="muted">You can withdraw this application until we make a decision. Nothing is charged.</p>
                  <button matButton="outlined" class="danger help" type="button" (click)="confirming.set(true)">Withdraw application</button>
                } @else {
                  <form class="stack" novalidate (submit)="$event.preventDefault(); withdraw()">
                    <mat-form-field subscriptSizing="dynamic"><mat-label>Reason (optional)</mat-label>
                      <textarea matInput rows="2" maxlength="500" [value]="reason()" (input)="reason.set($any($event.target).value)"></textarea></mat-form-field>
                    <div class="row end">
                      <button matButton type="button" (click)="confirming.set(false)">Keep it</button>
                      <button matButton="filled" class="danger-fill" type="submit" [disabled]="withdrawing()">{{ withdrawing() ? 'Withdrawing…' : 'Withdraw' }}</button>
                    </div>
                  </form>
                }
              </section>
            }
          </div>
        </div>
      }
    </div>
  `,
  styles: `
    .doc { display: flex; flex-wrap: wrap; gap: 8px 10px; align-items: center; padding: 12px 0; border-top: 1px solid var(--line); }
    .grow { flex: 1 1 190px; display: grid; min-width: 0; overflow-wrap: anywhere; }
    .error { color: var(--bad); }
    .help { margin-top: 12px; }
    .danger { color: var(--bad); border-color: color-mix(in srgb, var(--bad) 45%, transparent); }
    .danger-fill { --mat-button-filled-container-color: var(--bad); --mat-button-filled-label-text-color: #fff; }
    mat-form-field { width: 100%; }
  `,
})
export class ApplicationPage {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);
  readonly id = input.required<string>();

  protected readonly resource = httpResource<ApplicationDetail>(() => `/api/v1/applications/${this.id()}`);
  protected readonly data = latest(this.resource);
  protected readonly uploading = signal<KycDocumentType | null>(null);
  protected readonly confirming = signal(false);
  protected readonly withdrawing = signal(false);
  protected readonly reason = signal('');
  protected readonly documents = computed(() =>
    KYC_TYPES.map((type) => ({ type, document: this.data()?.documents.find((d) => d.type === type) })));
  protected readonly missing = computed(() => (this.data()?.missingDocuments ?? []).map(label).join(', '));

  protected async upload(type: KycDocumentType, event: Event): Promise<void> {
    const field = event.target as HTMLInputElement;
    const file = field.files?.[0];
    field.value = '';
    if (!file) return;
    const problem = fileProblem(file);
    if (problem) {
      this.toast.error(problem);
      return;
    }
    this.uploading.set(type);
    try {
      await this.api.uploadDocument(this.id(), type, file);
      this.toast.show(`${label(type)} uploaded.`);
      this.resource.reload();
    } catch (error) {
      this.toast.error(error);
    } finally {
      this.uploading.set(null);
    }
  }

  protected async withdraw(): Promise<void> {
    this.withdrawing.set(true);
    try {
      await this.api.withdrawApplication(this.id(), this.reason().trim() || null);
      this.toast.show('Application withdrawn.');
      this.confirming.set(false);
      this.resource.reload();
    } catch (error) {
      this.toast.error(error);
    } finally {
      this.withdrawing.set(false);
    }
  }

  protected view = (document: KycDocument) => this.api.openDocument(this.id(), document.id).catch((error) => this.toast.error(error));
}
