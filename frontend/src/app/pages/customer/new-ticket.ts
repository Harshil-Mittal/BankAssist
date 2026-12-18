import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, effect, inject, input, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MatButton } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { Router, RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { applyServerErrors, fieldError } from '../../core/errors';
import { ApplicationListItem, Paged } from '../../core/models';
import { notBlank } from '../../core/validators';

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MatButton, MatFormFieldModule, MatInput, MatSelectModule, ReactiveFormsModule, RouterLink],
  template: `
    <div class="page narrow">
      <div><h1>How can we help?</h1><p class="muted">Please leave out passwords, OTPs and full card numbers. We never need them.</p></div>
      <form class="panel stack" [formGroup]="form" (ngSubmit)="submit()">
        @if (problem()) { <div class="notice bad" role="alert">{{ problem() }}</div> }
        <mat-form-field><mat-label>Subject</mat-label><input matInput formControlName="subject" maxlength="150"><mat-error>{{ error(form.controls.subject) }}</mat-error></mat-form-field>
        @if (applications.hasValue() && applications.value().items.length) {
          <mat-form-field><mat-label>About an application (optional)</mat-label>
            <mat-select formControlName="applicationId">
              <mat-option value="">None</mat-option>
              @for (item of applications.value().items; track item.id) { <mat-option [value]="item.id">{{ item.productName }}, {{ item.reference }}</mat-option> }
            </mat-select></mat-form-field>
        }
        <mat-form-field><mat-label>Message</mat-label><textarea matInput rows="7" formControlName="description" maxlength="4000"></textarea><mat-error>{{ error(form.controls.description) }}</mat-error></mat-form-field>
        <div class="row end"><a matButton routerLink="/app/tickets">Cancel</a><button matButton="filled" type="submit" [disabled]="busy()">{{ busy() ? 'Sending…' : 'Send' }}</button></div>
      </form>
    </div>
  `,
})
export class NewTicket {
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  /** The application id from the query string, when the user came from its page. */
  readonly application = input<string>();

  protected readonly applications = httpResource<Paged<ApplicationListItem>>(() => '/api/v1/applications/mine?pageSize=50');
  protected readonly form = inject(NonNullableFormBuilder).group({ subject: ['', notBlank], description: ['', notBlank], applicationId: [''] });
  protected readonly busy = signal(false);
  protected readonly problem = signal('');
  protected readonly error = fieldError;

  constructor() {
    effect(() => this.form.controls.applicationId.setValue(this.application() ?? ''));
    // The help chat passes its conversation along, so the customer does not have to explain again.
    const state = this.router.currentNavigation()?.extras.state as { subject?: string; description?: string } | undefined;
    if (state?.subject || state?.description) this.form.patchValue({ subject: state.subject ?? '', description: state.description ?? '' });
  }

  protected async submit(): Promise<void> {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.busy()) return;
    this.busy.set(true);
    this.problem.set('');
    try {
      const { subject, description, applicationId } = this.form.getRawValue();
      const ticket = await this.api.createTicket(subject.trim(), description.trim(), applicationId || null);
      await this.router.navigate(['/app/tickets', ticket.id], { replaceUrl: true });
    } catch (error) {
      this.problem.set(applyServerErrors(this.form, error) ?? '');
    } finally {
      this.busy.set(false);
    }
  }
}
