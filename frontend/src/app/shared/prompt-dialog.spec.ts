import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { vi } from 'vitest';
import { Prompt, ask } from './prompt-dialog';

describe('ask', () => {
  const prompt: Prompt = { title: 'Reject?', message: 'The customer sees this.', confirm: 'Reject', input: { label: 'Reason', required: true, maxLength: 300 } };
  const submit = () => {
    const event = new Event('submit', { cancelable: true, bubbles: true });
    document.querySelector('mat-dialog-container form')!.dispatchEvent(event);
    return event;
  };

  it('needs a reason, then returns it without reloading the page', async () => {
    let result: string | null | undefined;
    void ask(TestBed.inject(MatDialog), prompt).then((value) => (result = value));
    await vi.waitFor(() => expect(document.querySelector('mat-dialog-container textarea')).not.toBeNull());

    expect(submit().defaultPrevented).toBe(true);
    await vi.waitFor(() => expect(document.querySelector('mat-error')?.textContent).toContain('required'));
    expect(result).toBeUndefined();

    const box = document.querySelector<HTMLTextAreaElement>('mat-dialog-container textarea')!;
    box.value = ' Not readable ';
    box.dispatchEvent(new Event('input'));
    submit();
    await vi.waitFor(() => expect(result).toBe('Not readable'));
  });
});
