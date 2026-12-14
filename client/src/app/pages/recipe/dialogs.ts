import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatRadioModule } from '@angular/material/radio';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';

/** „Am gătit-o!” — utilizatorul confirmă dacă a gătit din ce avea în cămară (anti-risipă). */
@Component({
  selector: 'app-cook-dialog',
  imports: [FormsModule, MatDialogModule, MatButtonModule, MatCheckboxModule],
  template: `
    <h2 mat-dialog-title>Ai gătit „{{ data.title }}”?</h2>
    <mat-dialog-content>
      <p>Marchează rețeta ca gătită. Autorul primește confirmarea că rețeta funcționează.</p>
      <mat-checkbox [(ngModel)]="fromPantry" data-test="from-pantry">Am gătit-o din ce aveam deja în cămară@if (!data.simple) { (anti-risipă)}</mat-checkbox>
      @if (data.matchPercent !== null) {
        <p class="muted small">Potrivirea cu cămara ta: {{ data.matchPercent }}% din ingredientele principale.
          @if (data.minPercent !== null && !data.simple) { Bonusul anti-risipă se acordă când ai cel puțin {{ data.minPercent }}% din ingredientele principale. }</p>
      }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button mat-dialog-close>Renunță</button>
      <button mat-flat-button [mat-dialog-close]="{ fromPantry }" data-test="cook-confirm">Da, am gătit-o!</button>
    </mat-dialog-actions>
  `
})
export class CookDialog {
  data = inject<{ title: string; fromPantry: boolean; matchPercent: number | null; minPercent: number | null; simple?: boolean }>(MAT_DIALOG_DATA);
  fromPantry = this.data.fromPantry;
}

/** Raportarea unei rețete sau a unei evaluări. */
@Component({
  selector: 'app-report-dialog',
  imports: [FormsModule, MatDialogModule, MatButtonModule, MatRadioModule, MatFormFieldModule, MatInputModule],
  template: `
    <h2 mat-dialog-title>Raportează {{ data.what }}</h2>
    <mat-dialog-content>
      <p class="muted small">Conținutul raportat de 3 utilizatori diferiți este ascuns automat până la verificarea administratorului.</p>
      <mat-radio-group [(ngModel)]="reason" class="reasons">
        @for (r of reasons; track r) { <mat-radio-button [value]="r">{{ r }}</mat-radio-button> }
        <mat-radio-button value="other">Alt motiv</mat-radio-button>
      </mat-radio-group>
      @if (reason === 'other') {
        <mat-form-field class="full">
          <mat-label>Descrie motivul</mat-label>
          <textarea matInput [(ngModel)]="other" maxlength="300" rows="3" data-test="report-other"></textarea>
        </mat-form-field>
      }
      @if (error()) { <div class="field-error">{{ error() }}</div> }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button mat-dialog-close>Renunță</button>
      <button mat-flat-button (click)="submit()" data-test="report-submit">Trimite raportarea</button>
    </mat-dialog-actions>
  `,
  styles: `.reasons { display: flex; flex-direction: column; gap: 4px; margin-bottom: 12px; }`
})
export class ReportDialog {
  data = inject<{ what: string }>(MAT_DIALOG_DATA);
  private ref = inject(MatDialogRef<ReportDialog>);
  reasons = ['Spam sau reclamă', 'Conținut ofensator', 'Conținut copiat (încalcă drepturile de autor)', 'Rețeta nu funcționează / informații greșite'];
  reason = '';
  other = '';
  error = signal<string | null>(null);

  submit() {
    const text = this.reason === 'other' ? this.other.trim() : this.reason;
    if (!text) { this.error.set('Alege sau scrie motivul raportării.'); return; }
    if (text.length < 3) { this.error.set('Motivul trebuie să aibă cel puțin 3 caractere.'); return; }
    this.ref.close(text);
  }
}
