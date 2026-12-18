import { ChangeDetectionStrategy, Component, computed, input, model } from '@angular/core';
import { LabelPipe } from './label.pipe';

/** Filters a list by status and shows how many items each status has. An empty value means all. */
@Component({
  selector: 'app-status-tabs',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [LabelPipe],
  template: `
    <div role="group" aria-label="Filter by status">
      <button type="button" [attr.aria-pressed]="value() === ''" (click)="value.set('')">All <span>{{ total() }}</span></button>
      @for (status of statuses(); track status) {
        <button type="button" [attr.aria-pressed]="value() === status" (click)="value.set(status)">{{ status | label }} <span>{{ counts()?.[status] ?? 0 }}</span></button>
      }
    </div>
  `,
  styles: `
    div { display: flex; gap: 4px; overflow-x: auto; padding: 0 12px; border-bottom: 1px solid var(--line); }
    button { flex: none; font: inherit; font-weight: 550; background: none; border: 0; border-bottom: 2px solid transparent; border-top: 2px solid transparent; padding: 12px 10px; color: var(--muted); cursor: pointer; }
    button:hover { color: var(--brand); }
    button:focus-visible { outline-offset: -3px; }
    button[aria-pressed='true'] { color: var(--brand); border-bottom-color: var(--accent); }
    span { display: inline-block; min-width: 24px; margin-left: 4px; padding: 1px 7px; border-radius: 999px; background: var(--chip); font-size: .78rem; font-variant-numeric: tabular-nums; text-align: center; }
    button[aria-pressed='true'] span { background: var(--accent-soft); color: var(--accent); }
  `,
})
export class StatusTabs {
  readonly statuses = input.required<string[]>();
  readonly counts = input.required<Record<string, number> | undefined>();
  readonly value = model.required<string>();
  protected readonly total = computed(() => Object.values(this.counts() ?? {}).reduce((sum, count) => sum + count, 0));
}
