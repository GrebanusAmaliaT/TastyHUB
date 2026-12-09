import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatRadioModule } from '@angular/material/radio';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Api } from '../../api/api';
import { apiChallengesIdEligibleRecipesGet, apiChallengesIdEntriesPost } from '../../api/functions';
import { ChallengeEntryDto, EligibleRecipeDto } from '../../api/models';
import { parseError } from '../../core/errors';
import { minutes } from '../../core/format';

export interface EnterDialogData { challengeId: number; title: string; ruleText: string; }

/** Dialog „Înscrie o rețetă”: rețetele proprii, cu motivul pentru care nu sunt eligibile. */
@Component({
  selector: 'app-enter-challenge-dialog',
  imports: [FormsModule, RouterLink, MatDialogModule, MatButtonModule, MatRadioModule, MatIconModule, MatProgressSpinnerModule],
  template: `
    <h2 mat-dialog-title>Înscrie o rețetă</h2>
    <mat-dialog-content>
      <p class="small">Provocarea <strong>{{ data.title }}</strong> · regula: {{ data.ruleText }}</p>
      @if (loading()) {
        <mat-spinner diameter="32"></mat-spinner>
      } @else if (recipes().length === 0) {
        <div class="empty">
          <mat-icon>menu_book</mat-icon>
          <p>Nu ai publicat încă nicio rețetă. Publică una care respectă regula și revino.</p>
          <a mat-flat-button routerLink="/publica" mat-dialog-close>Publică o rețetă</a>
        </div>
      } @else {
        <mat-radio-group [(ngModel)]="selected" class="list" aria-label="Alege rețeta">
          @for (e of recipes(); track e.recipe.id) {
            <mat-radio-button [value]="e.recipe.id" [attr.data-test]="'entry-option-' + e.recipe.id" (change)="error.set(null)">
              <div class="opt">
                <strong>{{ e.recipe.title }}</strong>
                <span class="muted small">{{ min(e.recipe.prepMinutes) }} · {{ e.recipe.categoryName }}</span>
                @if (e.eligible) {
                  <span class="small ok"><mat-icon inline>check_circle</mat-icon> Respectă regula</span>
                } @else {
                  <span class="small miss"><mat-icon inline>info</mat-icon> {{ e.reason }}</span>
                }
              </div>
            </mat-radio-button>
          }
        </mat-radio-group>
      }
      @if (error()) { <div class="form-error" role="alert" data-test="entry-error">{{ error() }}</div> }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button mat-dialog-close>Renunță</button>
      <button mat-flat-button [disabled]="!selected || saving()" (click)="submit()" data-test="entry-submit">Înscrie rețeta</button>
    </mat-dialog-actions>
  `,
  styles: `
    .list { display: flex; flex-direction: column; gap: 6px; }
    .opt { display: flex; flex-direction: column; padding: 4px 0; }
    mat-spinner { margin: 16px auto; }
    .form-error { margin-top: 12px; }
  `
})
export class EnterChallengeDialog {
  data = inject<EnterDialogData>(MAT_DIALOG_DATA);
  private ref = inject(MatDialogRef<EnterChallengeDialog, ChallengeEntryDto>);
  private api = inject(Api);
  recipes = signal<EligibleRecipeDto[]>([]);
  loading = signal(true);
  saving = signal(false);
  error = signal<string | null>(null);
  selected: number | null = null;
  min = minutes;

  constructor() { void this.load(); }

  async load() {
    try {
      this.recipes.set(await this.api.invoke(apiChallengesIdEligibleRecipesGet, { id: this.data.challengeId }));
    } catch (e) {
      this.error.set(parseError(e).message);
    } finally {
      this.loading.set(false);
    }
  }

  async submit() {
    if (!this.selected) return;
    this.saving.set(true);
    this.error.set(null);
    try {
      const entry = await this.api.invoke(apiChallengesIdEntriesPost, { id: this.data.challengeId, body: { recipeId: this.selected } });
      this.ref.close(entry);
    } catch (e) {
      const err = parseError(e);
      this.error.set(err.fieldErrors['recipeId']?.[0] ?? err.message);
    } finally {
      this.saving.set(false);
    }
  }
}
