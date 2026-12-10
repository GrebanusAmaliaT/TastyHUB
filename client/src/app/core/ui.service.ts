import { Injectable, inject } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { firstValueFrom } from 'rxjs';
import { ConfirmDialog, ConfirmData } from '../shared/confirm-dialog';
import { parseError } from './errors';

/** Dimensiuni standard pentru dialoguri (o singură sursă, responsive prin maxWidth). */
export const DIALOG = {
  sm: { width: '420px', maxWidth: '95vw' },
  md: { width: '460px', maxWidth: '95vw' },
  lg: { width: '520px', maxWidth: '95vw' },
  auto: { maxWidth: '95vw' },
} as const;

/** Mesaje scurte (snackbar) și dialoguri de confirmare. */
@Injectable({ providedIn: 'root' })
export class Ui {
  private snack = inject(MatSnackBar);
  private dialog = inject(MatDialog);

  ok(message: string, duration = 3500) {
    this.snack.open(message, 'OK', { duration, panelClass: 'snack-success' });
  }

  error(errOrMessage: unknown) {
    const message = typeof errOrMessage === 'string' ? errOrMessage : parseError(errOrMessage).message;
    this.snack.open(message, 'Închide', { duration: 6000, panelClass: 'snack-error' });
  }

  info(message: string, duration = 4000) {
    this.snack.open(message, 'OK', { duration });
  }

  confirm(data: ConfirmData): Promise<boolean> {
    return firstValueFrom(this.dialog.open(ConfirmDialog, { data, ...DIALOG.sm }).afterClosed())
      .then((r) => !!r);
  }
}
