import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/** A person's initials. Decorative: the name is always written next to it. */
@Component({
  selector: 'app-avatar',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `{{ initials() }}`,
  host: { 'aria-hidden': 'true' },
  styles: `
    :host { flex: none; display: inline-grid; place-items: center; width: 36px; height: 36px; border-radius: 50%; background: var(--avatar); color: var(--brand); font-size: .76rem; font-weight: 600; line-height: 1; }
    :host(.dark) { background: var(--brand); color: var(--on-brand); }
  `,
})
export class Avatar {
  readonly name = input.required<string>();
  protected readonly initials = computed(() => {
    const words = this.name().trim().split(/\s+/);
    return ((words[0]?.[0] ?? '') + (words.length > 1 ? words.at(-1)![0] : '')).toUpperCase();
  });
}
