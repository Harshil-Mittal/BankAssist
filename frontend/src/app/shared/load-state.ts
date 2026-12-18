import { HttpResourceRef } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { MatProgressBar } from '@angular/material/progress-bar';
import { errorMessage } from '../core/errors';

/** Shows that a resource is loading, or why it failed with a way to try again. */
@Component({
  selector: 'app-load-state',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MatButton, MatIcon, MatProgressBar],
  template: `
    @if (of().error(); as error) {
      <div class="notice bad" role="alert">
        <mat-icon>error_outline</mat-icon>
        <span class="spacer">{{ message() }}</span>
        <button matButton type="button" (click)="of().reload()">Try again</button>
      </div>
    } @else if (of().isLoading()) {
      <mat-progress-bar mode="indeterminate" aria-label="Loading" />
    }
  `,
  styles: `:host { display: block; } :host:empty { display: none; } .notice { align-items: center; }`,
})
export class LoadState {
  readonly of = input.required<HttpResourceRef<unknown>>();
  protected readonly message = computed(() => errorMessage(unwrap(this.of().error())));
}

// Angular may wrap the HttpErrorResponse when a resource exposes it.
const unwrap = (error: Error | undefined): unknown => error?.cause ?? error;
