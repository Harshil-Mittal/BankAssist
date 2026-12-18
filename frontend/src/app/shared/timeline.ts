import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { ApplicationStatus, StatusChange } from '../core/models';
import { LabelPipe } from './label.pipe';

const PATH: ApplicationStatus[] = ['Submitted', 'UnderReview', 'KycVerified', 'Approved'];

/** The path an application takes: what has happened, when, by whom, and what comes next. */
@Component({
  selector: 'app-timeline',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, LabelPipe],
  template: `
    <ol>
      @for (change of history(); track change.changedAt; let last = $last) {
        <li [class.bad]="change.toStatus === 'Rejected'" [class.ended]="change.toStatus === 'Withdrawn'" [attr.aria-current]="last ? 'step' : null">
          <strong>{{ change.toStatus | label }}</strong>
          <span class="muted small">{{ change.changedAt | date: 'd MMM y, h:mm a' }} by {{ change.changedBy }}</span>
          @if (change.remarks) { <p class="prewrap">{{ change.remarks }}</p> }
        </li>
      }
      @for (status of upcoming(); track status) {
        <li class="next"><strong>{{ status | label }}</strong></li>
      }
    </ol>
  `,
  styles: `
    ol { list-style: none; margin: 0; padding: 0; }
    li { position: relative; padding: 0 0 20px 28px; display: grid; gap: 2px; }
    li::before { content: ''; position: absolute; left: 3px; top: 5px; width: 12px; height: 12px; border-radius: 50%; background: var(--brand); z-index: 1; }
    li:not(:last-child)::after { content: ''; position: absolute; left: 8px; top: 10px; bottom: -6px; width: 2px; background: var(--line); }
    li:last-child { padding-bottom: 0; }
    li.bad::before { background: var(--bad); }
    li.ended::before { background: var(--muted); }
    li.next { color: var(--muted); strong { font-weight: 500; } }
    li.next::before { background: var(--surface); border: 2px solid var(--line-strong); }
    p { margin-top: 4px; }
  `,
})
export class Timeline {
  readonly history = input.required<StatusChange[]>();
  protected readonly upcoming = computed(() => {
    const current = this.history().at(-1)?.toStatus;
    return !current || current === 'Rejected' || current === 'Withdrawn' ? [] : PATH.slice(PATH.indexOf(current) + 1);
  });
}
