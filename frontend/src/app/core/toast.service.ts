import { Injectable, inject } from '@angular/core';
import { MatSnackBar } from '@angular/material/snack-bar';
import { errorMessage } from './errors';

@Injectable({ providedIn: 'root' })
export class ToastService {
  private readonly snackBar = inject(MatSnackBar);

  show = (message: string) => this.snackBar.open(message, undefined, { duration: 4000 });
  error = (error: unknown) => this.snackBar.open(typeof error === 'string' ? error : errorMessage(error), 'Close', { duration: 8000 });
}
