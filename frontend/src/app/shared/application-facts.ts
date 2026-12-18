import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { ApplicationDetail } from '../core/models';
import { LabelPipe } from './label.pipe';

@Component({
  selector: 'app-application-facts',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, DatePipe, LabelPipe],
  template: `
    <dl class="facts">
      <div><dt>Product</dt><dd>{{ of().productName }}</dd></div>
      @if (of().requestedAmount !== null) { <div><dt>Amount</dt><dd>{{ of().requestedAmount | currency: 'INR' : 'symbol' : '1.0-2' }}</dd></div> }
      @if (of().tenureMonths) { <div><dt>Term</dt><dd>{{ of().tenureMonths }} months</dd></div> }
      <div><dt>Annual income</dt><dd>{{ of().annualIncome | currency: 'INR' : 'symbol' : '1.0-2' }}</dd></div>
      <div><dt>Employment</dt><dd>{{ of().employmentType | label }}</dd></div>
      @if (of().purpose) { <div><dt>Purpose</dt><dd>{{ of().purpose }}</dd></div> }
      <div><dt>Applied</dt><dd>{{ of().createdAt | date: 'd MMM y, h:mm a' }}</dd></div>
    </dl>
  `,
})
export class ApplicationFacts {
  readonly of = input.required<ApplicationDetail>();
}
