import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, linkedSignal, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButton } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIcon } from '@angular/material/icon';
import { MatInput } from '@angular/material/input';
import { MatProgressBar } from '@angular/material/progress-bar';
import { ApiService } from '../../core/api.service';
import { errorMessage } from '../../core/errors';
import { AiInsight } from '../../core/models';
import { Badge } from '../../shared/badge';

/** 'global.anthropic.claude-opus-5-5' becomes 'Claude Opus 5.5'. Other ids are shown as they are. */
export function modelName(id: string): string {
  if (id === 'fake') return 'Sample result, no AI model was called';
  if (id.startsWith('groq/')) return `${id.split('/').at(-1)} on Groq`;
  const [, family, major, minor] = /claude-([a-z]+)-(\d+)(?:-(\d{1,2})(?!\d))?/.exec(id) ?? [];
  return family ? `Claude ${family[0].toUpperCase()}${family.slice(1)} ${minor ? `${major}.${minor}` : major} on Amazon Bedrock` : id;
}

/** The AI assistant. It only drafts: nothing reaches the customer until the agent sends it from the reply box. */
@Component({
  selector: 'app-ai-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Badge, DatePipe, FormsModule, MatButton, MatFormFieldModule, MatIcon, MatInput, MatProgressBar],
  template: `
    <section aria-labelledby="ai-title">
      <header>
        <div class="title">
          <h2 id="ai-title">AI assistant</h2>
          <p class="muted small">Draft only. Nothing is sent to the customer from here.</p>
        </div>
        @if (!insight()) { <p class="intro">Summarises the ticket, scores the customer's sentiment, suggests next steps and drafts a reply. PAN, Aadhaar, phone numbers and emails are masked first.</p> }
        <button [matButton]="insight() ? 'outlined' : 'filled'" type="button" [disabled]="busy()" (click)="analyse()">{{ busy() ? 'Analysing…' : insight() ? 'Analyse again' : 'Analyse with AI' }}</button>
      </header>
      @if (busy()) { <mat-progress-bar mode="indeterminate" aria-label="Analysing" /> }
      @if (problem() || insight()) {
        <div class="stack body">
          @if (problem()) { <div class="notice bad" role="alert">{{ problem() }}</div> }
          @if (insight(); as result) {
            @if (result.isStale) { <div class="notice warn"><mat-icon>update</mat-icon>The customer has written again. Analyse again for an up-to-date result.</div> }
            <div><h3>Summary</h3><p>{{ result.summary }}</p></div>
            <div>
              <div class="row"><h3>Customer sentiment</h3><span class="spacer"></span><app-badge [value]="result.sentiment" /></div>
              <div class="meter" aria-hidden="true"><span [style.left.%]="(result.sentimentScore + 1) * 50"></span></div>
              <div class="scale small muted"><span>Negative</span><span>Score {{ result.sentimentScore.toFixed(2) }}</span><span>Positive</span></div>
            </div>
            <div><h3>Next best actions</h3>
              <ol>@for (item of result.nextBestActions; track $index) {
                <li><div class="row"><strong>{{ item.action }}</strong><span class="spacer"></span><app-badge [value]="item.priority" /></div><span class="muted small">{{ item.reason }}</span></li>
              }</ol></div>
            <div><h3>Suggested reply</h3>
              <mat-form-field subscriptSizing="dynamic"><mat-label>Edit before using</mat-label><textarea matInput rows="9" [(ngModel)]="draft"></textarea></mat-form-field>
              <button class="use" matButton="filled" type="button" [disabled]="!draft().trim()" (click)="useReply.emit(draft().trim())">Use reply</button>
              <p class="muted small">Copies it to the reply box. You review it and send it.</p></div>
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
    .body { padding: 18px 20px; gap: 20px; }
    h3 { margin-bottom: 4px; font-size: .78rem; font-weight: 600; color: var(--muted); text-transform: uppercase; letter-spacing: .05em; }
    .meter { position: relative; height: 6px; margin: 10px 6px 6px; border-radius: 3px; background: var(--meter); }
    .meter span { position: absolute; top: -4px; width: 14px; height: 14px; margin-left: -7px; border-radius: 50%; background: var(--surface); border: 3px solid var(--brand); }
    .scale { display: flex; justify-content: space-between; }
    ol { list-style: none; margin: 6px 0 0; padding: 0; display: grid; border: 1px solid var(--line); border-radius: 6px; }
    li { padding: 10px 12px; border-top: 1px solid var(--line); }
    li:first-child { border-top: 0; }
    li .row { flex-wrap: nowrap; align-items: flex-start; }
    li strong { font-weight: 600; }
    mat-form-field { width: 100%; margin-top: 8px; }
    .use { width: 100%; margin: 10px 0 6px; }
    .model { border-top: 1px solid var(--line); padding-top: 12px; overflow-wrap: anywhere; }
  `,
})
export class AiPanel {
  private readonly api = inject(ApiService);
  readonly ticketId = input.required<string>();
  readonly insight = input.required<AiInsight | null>();
  readonly analysed = output<AiInsight>();
  readonly useReply = output<string>();

  /** The agent's copy of the suggestion. A new analysis replaces it. */
  protected readonly draft = linkedSignal<string | undefined, string>({
    source: () => this.insight()?.id,
    computation: () => this.insight()?.suggestedReply ?? '',
  });
  protected readonly model = computed(() => modelName(this.insight()?.modelId ?? ''));
  protected readonly busy = signal(false);
  protected readonly problem = signal('');

  protected async analyse(): Promise<void> {
    this.busy.set(true);
    this.problem.set('');
    try {
      this.analysed.emit(await this.api.analyzeTicket(this.ticketId()));
    } catch (error) {
      this.problem.set(errorMessage(error));
    } finally {
      this.busy.set(false);
    }
  }
}
