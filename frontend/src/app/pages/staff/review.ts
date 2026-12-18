import { DatePipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { latest } from '../../core/latest';
import { ApplicationAssessment, ApplicationDetail, ApplicationStatus, KYC_TYPES, KycDocument } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { ApplicationFacts } from '../../shared/application-facts';
import { Avatar } from '../../shared/avatar';
import { Badge } from '../../shared/badge';
import { LabelPipe, label } from '../../shared/label.pipe';
import { LoadState } from '../../shared/load-state';
import { ask } from '../../shared/prompt-dialog';
import { Timeline } from '../../shared/timeline';
import { AssessmentPanel } from './assessment-panel';

const ACTIONS: Partial<Record<ApplicationStatus, string>> = {
  UnderReview: 'Start review', KycVerified: 'Confirm KYC', Approved: 'Approve', Rejected: 'Reject',
};

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ApplicationFacts, AssessmentPanel, Avatar, Badge, DatePipe, LabelPipe, LoadState, MatButton, RouterLink, Timeline],
  template: `
    <div class="page">
      <a class="back" routerLink="/agent/applications">All applications</a>
      <app-load-state [of]="resource" />
      @if (data(); as application) {
        <div class="row"><app-avatar class="dark" [name]="application.applicant?.fullName ?? ''" /><h1>{{ application.applicant?.fullName }}</h1><app-badge [value]="application.status" /><span class="muted">{{ application.reference }}</span></div>
        <div class="split">
          <div class="stack">
            <section class="panel">
              <h2>KYC documents</h2>
              @if (application.status === 'Submitted') { <p class="notice">Start the review to verify or reject documents.</p> }
              @for (row of documents(); track row.type) {
                <div class="doc">
                  <div class="grow"><strong>{{ row.type | label }}</strong>
                    @if (row.document; as doc) {
                      <span class="small muted">{{ doc.fileName }}, {{ doc.uploadedAt | date: 'd MMM, h:mm a' }}</span>
                      @if (doc.rejectionReason) { <span class="small error">{{ doc.rejectionReason }}</span> }
                    } @else { <span class="small muted">The customer has not uploaded this yet</span> }
                  </div>
                  @if (row.document; as doc) {
                    <app-badge [value]="doc.status" />
                    <button matButton type="button" (click)="view(doc)" [attr.aria-label]="'View ' + (row.type | label)">View</button>
                    @if (application.status === 'UnderReview' && doc.status === 'Pending') {
                      <button matButton="outlined" type="button" [disabled]="busy()" (click)="reviewDocument(doc, true)" [attr.aria-label]="'Verify ' + (row.type | label)">Verify</button>
                      <button matButton type="button" [disabled]="busy()" (click)="reviewDocument(doc, false)" [attr.aria-label]="'Reject ' + (row.type | label)">Reject</button>
                    }
                  }
                </div>
              }
            </section>
            @if (application.applicant; as person) {
              <section class="panel"><h2>Applicant</h2>
                <dl class="facts">
                  <div><dt>Email</dt><dd>{{ person.email }}</dd></div>
                  <div><dt>Mobile</dt><dd>{{ person.phone }}</dd></div>
                  <div><dt>Date of birth</dt><dd>{{ person.dateOfBirth | date: 'd MMM y' }}</dd></div>
                  <div><dt>PAN</dt><dd>{{ person.panMasked }}</dd></div>
                  <div><dt>Address</dt><dd>{{ person.addressLine }}, {{ person.city }}, {{ person.state }} {{ person.postalCode }}</dd></div>
                </dl></section>
            }
            <section class="panel"><h2>Application</h2><app-application-facts [of]="application" /></section>
          </div>
          <div class="stack">
            @if (application.allowedTransitions.length || assessment()) {
              <app-assessment-panel [applicationId]="application.id" [assessment]="assessment()"
                [canAssess]="application.allowedTransitions.length > 0" (assessed)="assessmentResource.set($event)" />
            }
            @if (application.allowedTransitions.length) {
              <section class="panel"><h2>Decision</h2>
                @if (kycBlocked()) { <p class="muted blocked">Verify all three documents to confirm KYC.</p> }
                <div class="row">
                  @for (next of application.allowedTransitions; track next) {
                    <button [matButton]="next === 'Rejected' ? 'outlined' : 'filled'" type="button" [disabled]="busy() || (next === 'KycVerified' && kycBlocked())" (click)="change(next)">{{ actions[next] }}</button>
                  }
                </div></section>
            }
            <section class="panel"><h2>History</h2><app-timeline [history]="application.history" /></section>
          </div>
        </div>
      }
    </div>
  `,
  styles: `
    .doc { display: flex; flex-wrap: wrap; gap: 8px 10px; align-items: center; padding: 12px 0; border-top: 1px solid var(--line); }
    .grow { flex: 1 1 190px; display: grid; min-width: 0; overflow-wrap: anywhere; }
    .error { color: var(--bad); }
    .blocked { margin-bottom: 12px; }
    .notice { margin-bottom: 12px; }
  `,
})
export class Review {
  private readonly api = inject(ApiService);
  private readonly dialog = inject(MatDialog);
  private readonly toast = inject(ToastService);
  readonly id = input.required<string>();

  protected readonly resource = httpResource<ApplicationDetail>(() => `/api/v1/applications/${this.id()}`);
  protected readonly data = latest(this.resource);
  protected readonly assessmentResource = httpResource<ApplicationAssessment | null>(() => `/api/v1/ai/applications/${this.id()}/assessment`);
  protected readonly assessment = computed(() => (this.assessmentResource.hasValue() ? this.assessmentResource.value() : null));
  protected readonly busy = signal(false);
  protected readonly actions = ACTIONS;
  protected readonly documents = computed(() =>
    KYC_TYPES.map((type) => ({ type, document: this.data()?.documents.find((d) => d.type === type) })));
  protected readonly kycBlocked = computed(() =>
    this.data()?.status === 'UnderReview' && this.documents().some((row) => row.document?.status !== 'Verified'));

  protected view = (document: KycDocument) => this.api.openDocument(this.id(), document.id).catch((error) => this.toast.error(error));

  protected async reviewDocument(document: KycDocument, approve: boolean): Promise<void> {
    let reason: string | null = null;
    if (!approve) {
      reason = await ask(this.dialog, {
        title: `Reject ${label(document.type)}`, message: 'The customer sees this reason and can upload a new file.', confirm: 'Reject document',
        input: { label: 'Reason', required: true, maxLength: 300 },
      });
      if (reason === null) return;
    }
    await this.run(() => this.api.reviewDocument(this.id(), document.id, approve, reason), `${label(document.type)} ${approve ? 'verified' : 'rejected'}.`);
  }

  protected async change(status: ApplicationStatus): Promise<void> {
    const rejecting = status === 'Rejected';
    const remarks = await ask(this.dialog, {
      title: `${ACTIONS[status]}?`, message: 'The customer is notified in the app and by email, and sees your remarks.', confirm: ACTIONS[status]!,
      input: { label: rejecting ? 'Reason' : 'Remarks (optional)', required: rejecting, maxLength: 500 },
    });
    if (remarks === null) return;
    await this.run(() => this.api.changeStatus(this.id(), status, remarks || null), `Application is now ${label(status).replace(/^[A-Z](?=[a-z])/, (c) => c.toLowerCase())}.`);
  }

  // Reloads after a failure too: it often means that a colleague changed the application first.
  private async run(action: () => Promise<unknown>, done: string): Promise<void> {
    this.busy.set(true);
    try {
      await action();
      this.toast.show(done);
    } catch (error) {
      this.toast.error(error);
    } finally {
      this.resource.reload();
      this.assessmentResource.reload();
      this.busy.set(false);
    }
  }
}
