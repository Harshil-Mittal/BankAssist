import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { MatIcon } from '@angular/material/icon';

@Component({
  selector: 'app-empty',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MatIcon],
  template: `<mat-icon>{{ icon() }}</mat-icon><h3>{{ title() }}</h3><p class="muted"><ng-content /></p>`,
  styles: `
    :host { display: grid; justify-items: center; gap: 6px; text-align: center; padding: 36px 20px; }
    mat-icon { font-size: 28px; width: 56px; height: 56px; line-height: 56px; margin-bottom: 6px; border-radius: 50%; background: var(--chip); color: var(--muted); }
  `,
})
export class Empty {
  readonly icon = input('inbox');
  readonly title = input.required<string>();
}
