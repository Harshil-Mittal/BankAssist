import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { label } from './label.pipe';

const TONES: Record<string, string> = {
  Approved: 'good', Verified: 'good', Resolved: 'good', Positive: 'good', Active: 'good', Approve: 'good',
  Rejected: 'bad', Urgent: 'bad', Negative: 'bad', Reject: 'bad',
  Pending: 'warn', AwaitingCustomer: 'warn', High: 'warn', NeedsInformation: 'warn',
  Submitted: 'info', UnderReview: 'info', KycVerified: 'info', Open: 'info', InProgress: 'info', Medium: 'info',
};

/** A status in words, with a colour that supports the words and never replaces them. */
@Component({
  selector: 'app-badge',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `{{ text() }}`,
  host: { '[class]': 'tone()' },
  styles: `
    :host { display: inline-block; padding: 1px 8px; border-radius: 4px; font-size: .76rem; font-weight: 600; line-height: 1.6; white-space: nowrap; background: var(--chip); color: var(--chip-text); }
    :host(.good) { background: var(--good-bg); color: var(--good); }
    :host(.bad) { background: var(--bad-bg); color: var(--bad); }
    :host(.warn) { background: var(--warn-bg); color: var(--warn); }
    :host(.info) { background: var(--info-bg); color: var(--info); }
  `,
})
export class Badge {
  readonly value = input.required<string>();
  protected readonly text = computed(() => label(this.value()));
  protected readonly tone = computed(() => TONES[this.value()] ?? '');
}
