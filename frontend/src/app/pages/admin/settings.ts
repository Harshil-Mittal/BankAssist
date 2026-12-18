import { DatePipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { MatProgressBar } from '@angular/material/progress-bar';
import { MatSlideToggle } from '@angular/material/slide-toggle';
import { ApiService } from '../../core/api.service';
import { AiProvider, AiProviderInfo, AiSettings, AiTestResult, DemoSignIn } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { LoadState } from '../../shared/load-state';
import { modelName } from '../staff/ai-panel';

const ABOUT: Record<AiProvider, { name: string; text: string; missing: string }> = {
  Groq: {
    name: 'Groq',
    text: 'An open model on Groq. Fast, and free within Groq’s daily limits.',
    missing: 'Needs a Groq API key in the server setting Ai__Groq__ApiKey.',
  },
  Bedrock: {
    name: 'Amazon Bedrock',
    text: 'Claude through Amazon Bedrock, in this AWS account. Choose it once the account’s Bedrock quota allows calls; Test shows whether it does.',
    missing: '',
  },
  Sample: {
    name: 'Sample engine',
    text: 'Built-in rules that need no AI model. Answers are marked as sample results.',
    missing: '',
  },
};

/** Admin settings. The AI provider is kept on the server, so a change applies to everyone at once, with no redeploy. */
@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, LoadState, MatButton, MatIcon, MatProgressBar, MatSlideToggle],
  template: `
    <div class="page narrow">
      <div><h1>Settings</h1><p class="muted">Changes here apply to everyone straight away.</p></div>

      <section class="panel" aria-labelledby="ai-heading">
        <h2 id="ai-heading">AI provider</h2>
        <p class="muted small intro">Answers the Ask BankAssist chat, ticket analysis and application assessments. If the chosen provider
          cannot answer, for example because a limit is reached, the sample engine answers instead and says so.</p>
        <app-load-state [of]="resource" />
        @if (settings(); as settings) {
          <div class="options" role="radiogroup" aria-labelledby="ai-heading">
            @for (option of settings.providers; track option.provider) {
              @let about = info(option.provider);
              @let result = tests()[option.provider];
              <div class="option" [class.chosen]="chosen() === option.provider" [class.off]="!option.configured">
                <label>
                  <input type="radio" name="provider" [value]="option.provider" [checked]="chosen() === option.provider"
                    [disabled]="!option.configured || saving()" (change)="chosen.set(option.provider)">
                  <span class="text">
                    <strong>{{ about.name }}</strong>
                    @if (settings.provider === option.provider) { <span class="tag">In use</span> }
                    <span class="muted small block">{{ about.text }}</span>
                    <span class="small block model">{{ option.model }}</span>
                    @if (!option.configured) { <span class="small block warn">{{ about.missing }}</span> }
                  </span>
                </label>
                @if (option.configured && option.provider !== 'Sample') {
                  <button matButton="outlined" type="button" (click)="test(option)" [disabled]="testing() === option.provider">
                    {{ testing() === option.provider ? 'Testing…' : 'Test' }}</button>
                }
                @if (testing() === option.provider) { <mat-progress-bar mode="indeterminate" class="full" /> }
                @if (result) {
                  <p class="result full small" [class.good]="result.succeeded" [class.bad]="!result.succeeded" role="status">
                    <mat-icon aria-hidden="true">{{ result.succeeded ? 'check_circle' : 'error' }}</mat-icon>
                    <span>@if (result.succeeded) {
                      Answered in {{ seconds(result) }} s by {{ model(result.modelId!) }}.
                    } @else { {{ result.message }} }</span>
                  </p>
                }
              </div>
            }
          </div>
          <div class="row footer">
            <span class="muted small grow">@if (settings.changedAt) {
              Last changed {{ settings.changedAt | date: 'd MMM y, h:mm a' }} by {{ settings.changedBy }}.
            } @else { Using the server's default. }</span>
            <button matButton="filled" type="button" (click)="save()" [disabled]="saving() || chosen() === settings.provider">
              {{ saving() ? 'Saving…' : 'Save' }}</button>
          </div>
        }
      </section>

      <section class="panel" aria-labelledby="demo-heading">
        <h2 id="demo-heading">Quick demo sign-in</h2>
        <p class="muted small intro">Adds Customer, Agent and Admin buttons to the sign-in page. They open the demo accounts
          without a password, so anyone with the link can look around. The normal sign-in keeps working either way.</p>
        <app-load-state [of]="demo" />
        @if (demoSettings(); as demo) {
          <div class="row">
            <mat-slide-toggle [checked]="demo.enabled" [disabled]="savingDemo()" (change)="setDemo($event.checked)">
              {{ demo.enabled ? 'On: the buttons are shown' : 'Off' }}</mat-slide-toggle>
          </div>
          @if (demo.changedAt) {
            <p class="muted small footer">Last changed {{ demo.changedAt | date: 'd MMM y, h:mm a' }} by {{ demo.changedBy }}.</p>
          }
        }
      </section>
    </div>
  `,
  styles: `
    .intro { margin: -4px 0 16px; max-width: 62ch; }
    .options { display: grid; gap: 10px; }
    .option { display: grid; grid-template-columns: 1fr auto; gap: 8px 12px; align-items: start; padding: 14px 16px;
      border: 1px solid var(--line); border-radius: var(--radius); }
    .option.chosen { border-color: var(--accent); box-shadow: inset 0 0 0 1px var(--accent); }
    .option.off { opacity: .75; }
    label { display: flex; gap: 12px; align-items: flex-start; cursor: pointer; }
    .off label { cursor: default; }
    input[type='radio'] { margin-top: 4px; width: 16px; height: 16px; flex: none; accent-color: var(--accent); }
    .block { display: block; margin-top: 2px; }
    .model { font-family: ui-monospace, monospace; font-size: .8rem; color: var(--muted); }
    .warn { color: var(--warn); }
    .tag { margin-left: 8px; padding: 1px 8px; border-radius: 999px; font-size: .75rem; background: var(--good-bg); color: var(--good); }
    .full { grid-column: 1 / -1; }
    .result { display: flex; gap: 8px; align-items: flex-start; margin: 0; padding: 8px 10px; border-radius: 8px; }
    .result mat-icon { font-size: 18px; width: 18px; height: 18px; flex: none; }
    .result.good { background: var(--good-bg); color: var(--good); }
    .result.bad { background: var(--bad-bg); color: var(--bad); }
    .footer { margin-top: 16px; }
    .grow { flex: 1; }
    @media (max-width: 600px) { .option { grid-template-columns: 1fr; } }
  `,
})
export class Settings {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  protected readonly resource = httpResource<AiSettings>(() => '/api/v1/settings/ai');
  protected readonly settings = computed(() => (this.resource.hasValue() ? this.resource.value() : undefined));
  protected readonly chosen = linkedSignal(() => this.settings()?.provider);
  protected readonly saving = signal(false);
  protected readonly testing = signal<AiProvider | null>(null);
  protected readonly tests = signal<Partial<Record<AiProvider, AiTestResult>>>({});

  protected readonly demo = httpResource<DemoSignIn>(() => '/api/v1/settings/demo-sign-in');
  protected readonly demoSettings = computed(() => (this.demo.hasValue() ? this.demo.value() : undefined));
  protected readonly savingDemo = signal(false);

  protected readonly info = (provider: AiProvider) => ABOUT[provider];
  protected readonly model = modelName;
  protected readonly seconds = (result: AiTestResult) => (result.milliseconds / 1000).toFixed(1);

  protected async test(option: AiProviderInfo) {
    this.testing.set(option.provider);
    try {
      const result = await this.api.testAiProvider(option.provider);
      this.tests.update((all) => ({ ...all, [option.provider]: result }));
    } catch (error) {
      this.toast.error(error);
    } finally {
      this.testing.set(null);
    }
  }

  protected async save() {
    const provider = this.chosen();
    if (!provider) return;
    this.saving.set(true);
    try {
      this.resource.set(await this.api.setAiProvider(provider));
      this.toast.show(`AI answers now come from ${ABOUT[provider].name}.`);
    } catch (error) {
      this.toast.error(error);
    } finally {
      this.saving.set(false);
    }
  }

  protected async setDemo(enabled: boolean) {
    this.savingDemo.set(true);
    try {
      this.demo.set(await this.api.setDemoSignIn(enabled));
      this.toast.show(enabled ? 'Quick demo sign-in is on.' : 'Quick demo sign-in is off.');
    } catch (error) {
      this.toast.error(error);
      this.demo.reload();
    } finally {
      this.savingDemo.set(false);
    }
  }
}
