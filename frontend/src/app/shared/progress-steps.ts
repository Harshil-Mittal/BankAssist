import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { ApplicationStatus } from '../core/models';
import { LabelPipe } from './label.pipe';

const PATH: ApplicationStatus[] = ['Submitted', 'UnderReview', 'KycVerified', 'Approved'];

/** How far an application has come, at a glance. The timeline has the dates and remarks. */
@Component({
  selector: 'app-progress-steps',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [LabelPipe],
  template: `
    <ol>
      @for (step of steps(); track step; let i = $index) {
        <li [class.done]="i <= reached()" [class.bad]="step === 'Rejected'" [class.ended]="step === 'Withdrawn'" [attr.aria-current]="i === reached() ? 'step' : null">{{ step | label }}</li>
      }
    </ol>
  `,
  styles: `
    ol { list-style: none; margin: 0; padding: 0; display: grid; grid-auto-flow: column; grid-auto-columns: 1fr; gap: 6px; font-size: .82rem; line-height: 1.3; color: var(--muted); }
    li { border-top: 3px solid var(--line); padding-top: 8px; }
    li.done { border-color: var(--accent); }
    li.done.bad { border-color: var(--bad); }
    li.done.ended { border-color: var(--line-strong); }
    li[aria-current] { color: var(--mat-sys-on-surface); font-weight: 650; }
  `,
})
export class ProgressSteps {
  readonly status = input.required<ApplicationStatus>();
  protected readonly steps = computed<ApplicationStatus[]>(() => (this.status() === 'Rejected' || this.status() === 'Withdrawn' ? ['Submitted', this.status()] : PATH));
  protected readonly reached = computed(() => this.steps().indexOf(this.status()));
}
