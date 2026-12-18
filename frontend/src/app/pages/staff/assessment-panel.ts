import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, output, signal } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { MatProgressBar } from '@angular/material/progress-bar';
import { ApiService } from '../../core/api.service';
import { errorMessage } from '../../core/errors';
import { ApplicationAssessment, RiskSignal } from '../../core/models';
import { Badge } from '../../shared/badge';
import { modelName } from './ai-panel';

const ICONS: Record<RiskSignal['kind'], string> = { Positive: 'check_circle', Caution: 'error', Concern: 'cancel' };

/** The AI assessment of an application. Advice only: the agent makes and records the decision. */
@Component({
  selector: 'app-assessment-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Badge, DatePipe, MatButton, MatIcon, MatProgressBar],
  template: `
    <section aria-labelledby="assessment-title">
      <header>
        <div class="title">
          <h2 id="assessment-title">AI assessment</h2>
          <p class="muted small">Advice only. The decision is yours, and the audit log notes whether it matched.</p>
        </div>
        @if (!assessment()) { <p class="intro">Checks the documents, the amount against the product's limits and, for loans and cards, what the applicant can afford. Name, contact details and ID numbers are not sent.</p> }
        @if (canAssess()) {
          <button [matButton]="assessment() ? 'outlined' : 'filled'" type="button" [disabled]="busy()" (click)="assess()">{{ busy() ? 'Assessing…' : assessment() ? 'Assess again' : 'Assess with AI' }}</button>
        }
      </header>
      @if (busy()) { <mat-progress-bar mode="indeterminate" aria-label="Assessing" /> }
      @if (problem() || assessment()) {
        <div class="stack body">
          @if (problem()) { <div class="notice bad" role="alert">{{ problem() }}</div> }
          @if (assessment(); as result) {
            @if (result.isStale && canAssess()) { <div class="notice warn"><mat-icon>update</mat-icon>The application has changed since this assessment. Assess again for an up-to-date result.</div> }
            <div class="verdict">
              <div><h3>Suggestion</h3><app-badge [value]="result.recommendation" /></div>
              <div><h3>Risk</h3><span class="risk" [class]="result.riskLevel">{{ result.riskLevel }} risk</span></div>
            </div>
            <div><h3>Summary</h3><p>{{ result.summary }}</p></div>
            <div><h3>What it found</h3>
              <ul>@for (signal of result.signals; track $index) {
                <li [class]="signal.kind"><mat-icon [attr.aria-label]="signal.kind">{{ icons[signal.kind] }}</mat-icon>
                  <div><strong>{{ signal.label }}</strong><span class="muted small">{{ signal.detail }}</span></div></li>
              }</ul></div>
            <div><h3>Why</h3><p>{{ result.reasoning }}</p></div>
            <p class="muted small model">{{ model() }}, {{ result.createdAt | date: 'd MMM, h:mm a' }}</p>
          }
        </div>
      }
    </section>
  `,
  styles: `
    section { background: var(--surface); border: 1px solid var(--line); border-radius: var(--radius); overflow: hidden; }
    header { padding: 16px 20px; display: grid; gap: 12px; border-bottom: 1px solid var(--line); background: var(--surface-2); }
    .title p { margin-top: 2px; }
    .intro { color: var(--text-2); }
    header button { justify-self: start; }
    .body { padding: 18px 20px; gap: 18px; }
    h3 { margin-bottom: 4px; font-size: .78rem; font-weight: 600; color: var(--muted); text-transform: uppercase; letter-spacing: .05em; }
    .verdict { display: flex; gap: 32px; flex-wrap: wrap; }
    .risk { font-weight: 600; font-size: .9rem; }
    .risk.Low { color: var(--good); } .risk.Medium { color: var(--warn); } .risk.High { color: var(--bad); }
    ul { list-style: none; margin: 6px 0 0; padding: 0; display: grid; border: 1px solid var(--line); border-radius: 6px; }
    li { display: flex; gap: 10px; align-items: flex-start; padding: 10px 12px; border-top: 1px solid var(--line); }
    li:first-child { border-top: 0; }
    li div { display: grid; min-width: 0; overflow-wrap: anywhere; }
    li strong { font-weight: 600; }
    li mat-icon { flex: none; font-size: 20px; width: 20px; height: 20px; margin-top: 1px; }
    li.Positive mat-icon { color: var(--good); } li.Caution mat-icon { color: var(--warn); } li.Concern mat-icon { color: var(--bad); }
    .model { border-top: 1px solid var(--line); padding-top: 12px; overflow-wrap: anywhere; }
  `,
})
export class AssessmentPanel {
  private readonly api = inject(ApiService);
  readonly applicationId = input.required<string>();
  readonly assessment = input.required<ApplicationAssessment | null>();
  /** False once the application is decided or withdrawn: the last assessment stays on view. */
  readonly canAssess = input(true);
  readonly assessed = output<ApplicationAssessment>();

  protected readonly icons = ICONS;
  protected readonly model = computed(() => modelName(this.assessment()?.modelId ?? ''));
  protected readonly busy = signal(false);
  protected readonly problem = signal('');

  protected async assess(): Promise<void> {
    this.busy.set(true);
    this.problem.set('');
    try {
      this.assessed.emit(await this.api.assessApplication(this.applicationId()));
    } catch (error) {
      this.problem.set(errorMessage(error));
    } finally {
      this.busy.set(false);
    }
  }
}
