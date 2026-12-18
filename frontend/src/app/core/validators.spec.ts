import { FormControl } from '@angular/forms';
import { adult, fileProblem, strongPassword } from './validators';

describe('validators', () => {
  it.each([['Short1!', false], ['alllowercase1!', false], ['NoDigitsHere!', false], ['NoSymbol1234', false], ['Correct-Horse-9', true]])(
    'checks the password %s', (value, ok) => expect(strongPassword(new FormControl(value)) === null).toBe(ok));

  it('accepts a customer from the 18th birthday on', () => {
    const iso = (date: Date) => `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
    const now = new Date();
    expect(adult(new FormControl(iso(new Date(now.getFullYear() - 18, now.getMonth(), now.getDate()))))).toBeNull();
    expect(adult(new FormControl(iso(new Date(now.getFullYear() - 18, now.getMonth(), now.getDate() + 1))))).not.toBeNull();
  });

  it('checks the type and size of a file', () => {
    expect(fileProblem(new File(['x'], 'pan.PDF'))).toBeNull();
    expect(fileProblem(new File(['x'], 'pan.exe'))).toContain('PDF, JPG or PNG');
    expect(fileProblem(new File([], 'pan.pdf'))).toContain('empty');
    expect(fileProblem(new File([new Uint8Array(5 * 1024 * 1024 + 1)], 'pan.pdf'))).toContain('5 MB');
  });
});
