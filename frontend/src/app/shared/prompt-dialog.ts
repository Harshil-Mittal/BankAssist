import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatButton } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialog, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { firstValueFrom } from 'rxjs';
import { fieldError } from '../core/errors';
import { notBlank } from '../core/validators';

export interface Prompt {
  title: string;
  message: string;
  confirm: string;
  /** Asks for text as well. Without it the dialog only asks for confirmation. */
  input?: { label: string; required: boolean; maxLength: number };
}

/** Asks the user to confirm. Resolves to the text entered, '' if none was asked for, or null if cancelled. */
export const ask = (dialog: MatDialog, prompt: Prompt): Promise<string | null> =>
  firstValueFrom(dialog.open<PromptDialog, Prompt, string>(PromptDialog, { data: prompt, width: '460px' }).afterClosed())
    .then((value) => value ?? null);

@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, MatButton, MatDialogModule, MatFormFieldModule, MatInput],
  template: `
    <h2 mat-dialog-title>{{ data.title }}</h2>
    <form novalidate (submit)="$event.preventDefault(); submit()">
      <mat-dialog-content class="stack">
        <p>{{ data.message }}</p>
        @if (data.input; as input) {
          <mat-form-field>
            <mat-label>{{ input.label }}</mat-label>
            <textarea matInput rows="3" [formControl]="text" [maxlength]="input.maxLength" [required]="input.required"></textarea>
            <mat-error>{{ error(text) }}</mat-error>
          </mat-form-field>
        }
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button matButton type="button" mat-dialog-close>Cancel</button>
        <button matButton="filled" type="submit">{{ data.confirm }}</button>
      </mat-dialog-actions>
    </form>
  `,
})
export class PromptDialog {
  protected readonly data = inject<Prompt>(MAT_DIALOG_DATA);
  private readonly ref = inject<MatDialogRef<PromptDialog, string>>(MatDialogRef);
  protected readonly text = new FormControl('', { nonNullable: true, validators: this.data.input?.required ? [notBlank] : [] });
  protected readonly error = fieldError;

  protected submit(): void {
    this.text.markAsTouched();
    if (this.text.valid) this.ref.close(this.text.value.trim());
  }
}
