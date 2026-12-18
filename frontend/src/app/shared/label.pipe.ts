import { Pipe, PipeTransform } from '@angular/core';

const SPECIAL: Record<string, string> = {
  Pan: 'PAN card', Aadhaar: 'Aadhaar card', KycVerified: 'KYC verified', SelfEmployed: 'Self-employed', AwaitingCustomer: 'Awaiting customer',
  NeedsInformation: 'Ask for more information',
};

/** 'UnderReview' becomes 'Under review'. */
export function label(value: string): string {
  if (SPECIAL[value]) return SPECIAL[value];
  const words = value.replace(/([a-z])([A-Z])/g, '$1 $2').toLowerCase();
  return words.charAt(0).toUpperCase() + words.slice(1);
}

@Pipe({ name: 'label' })
export class LabelPipe implements PipeTransform {
  transform = (value: string | null | undefined) => (value ? label(value) : '');
}
