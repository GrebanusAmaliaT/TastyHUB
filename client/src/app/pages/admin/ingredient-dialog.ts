import { Component, computed, inject, signal } from '@angular/core';
import { FormControl, NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatAutocompleteModule } from '@angular/material/autocomplete';
import { Api } from '../../api/api';
import { apiAdminIngredientsIdPut, apiAdminIngredientsPost } from '../../api/functions';
import { AllergenDto, IngredientDto } from '../../api/models';
import { applyServerErrors, parseError } from '../../core/errors';
import { V } from '../../core/validators';
import { errorOf } from '../../shared/field-error';
import { IngredientPicker } from '../../shared/ingredient-picker';

export interface IngredientDialogData {
  ingredient: IngredientDto | null;
  allergens: AllergenDto[];
  categories: string[];
  parentName: string | null;
}

@Component({
  selector: 'app-ingredient-dialog',
  imports: [ReactiveFormsModule, MatDialogModule, MatFormFieldModule, MatInputModule, MatSelectModule, MatCheckboxModule,
    MatButtonModule, MatIconModule, MatAutocompleteModule, IngredientPicker],
  template: `
    <h2 mat-dialog-title>{{ data.ingredient ? 'Editează ingredientul' : 'Ingredient nou' }}</h2>
    <mat-dialog-content>
      <form [formGroup]="form" class="form" (ngSubmit)="save()" id="ingForm">
        <mat-form-field>
          <mat-label>Nume</mat-label>
          <input matInput formControlName="name" maxlength="60" data-test="ing-name">
          <mat-error>{{ errorOf(form.controls.name) }}</mat-error>
        </mat-form-field>
        <mat-form-field>
          <mat-label>Categorie</mat-label>
          <input matInput formControlName="category" [matAutocomplete]="cats" maxlength="60" data-test="ing-category">
          <mat-autocomplete #cats="matAutocomplete">
            @for (c of filteredCategories(); track c) { <mat-option [value]="c">{{ c }}</mat-option> }
          </mat-autocomplete>
          <mat-error>{{ errorOf(form.controls.category) }}</mat-error>
        </mat-form-field>

        <div class="parent">
          <span class="small muted">Ingredient părinte (ex. „roșii cherry” → „roșii”):</span>
          @if (parentName()) {
            <div class="row">
              <span class="tag">{{ parentName() }}</span>
              <button mat-button type="button" (click)="clearParent()">Elimină părintele</button>
            </div>
          } @else {
            <app-ingredient-picker label="Alege părintele (opțional)" testId="ing-parent"
              [exclude]="data.ingredient ? [data.ingredient.id] : []" (picked)="setParent($event)" />
          }
          @if (form.controls.parentId.errors) { <div class="field-error">{{ errorOf(form.controls.parentId) }}</div> }
        </div>

        <mat-form-field>
          <mat-label>Sinonime (separate prin virgulă)</mat-label>
          <input matInput formControlName="synonyms" data-test="ing-synonyms" placeholder="ex. tomate, pătlăgele roșii">
          <mat-error>{{ errorOf(form.controls.synonyms) }}</mat-error>
        </mat-form-field>

        <mat-form-field>
          <mat-label>Alergeni</mat-label>
          <mat-select formControlName="allergenIds" multiple data-test="ing-allergens">
            @for (a of data.allergens; track a.id) { <mat-option [value]="a.id">{{ a.name }}</mat-option> }
          </mat-select>
        </mat-form-field>

        <div class="flags">
          <mat-checkbox formControlName="isBasic">Ingredient de bază (presupus mereu în cămară)</mat-checkbox>
          <mat-checkbox formControlName="isAnimalOrigin">De origine animală (nu e de post)</mat-checkbox>
          <mat-checkbox formControlName="containsMeat">Conține carne sau pește (nu e vegetarian)</mat-checkbox>
        </div>
        @if (error()) { <div class="form-error">{{ error() }}</div> }
      </form>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button mat-dialog-close type="button">Renunță</button>
      <button mat-flat-button type="submit" form="ingForm" [disabled]="saving()" data-test="ing-save">Salvează</button>
    </mat-dialog-actions>
  `,
  styles: `
    .form { display: flex; flex-direction: column; min-width: min(480px, 80vw); padding-top: 4px; }
    .parent { margin-bottom: 12px; display: flex; flex-direction: column; gap: 4px; }
    .flags { display: flex; flex-direction: column; margin-bottom: 8px; }
  `
})
export class IngredientDialog {
  data = inject<IngredientDialogData>(MAT_DIALOG_DATA);
  private ref = inject(MatDialogRef<IngredientDialog>);
  private api = inject(Api);
  private fb = inject(NonNullableFormBuilder);
  errorOf = errorOf;
  saving = signal(false);
  error = signal<string | null>(null);
  parentName = signal<string | null>(this.data.parentName);

  form = this.fb.group({
    name: this.fb.control(this.data.ingredient?.name ?? '', [V.required('Numele ingredientului este obligatoriu.'),
      V.maxLength(60, 'Numele poate avea cel mult 60 de caractere.')]),
    category: this.fb.control(this.data.ingredient?.category ?? '', [V.required('Categoria este obligatorie.'),
      V.maxLength(60, 'Categoria poate avea cel mult 60 de caractere.')]),
    parentId: new FormControl<number | null>(this.data.ingredient?.parentId ?? null),
    synonyms: this.fb.control((this.data.ingredient?.synonyms ?? []).join(', '), [(c) =>
      String(c.value).split(',').some((s) => s.trim().length > 60) ? { msg: 'Un sinonim poate avea cel mult 60 de caractere.' } : null]),
    allergenIds: this.fb.control<number[]>(this.data.ingredient?.allergenIds ?? []),
    isBasic: this.fb.control(this.data.ingredient?.isBasic ?? false),
    isAnimalOrigin: this.fb.control(this.data.ingredient?.isAnimalOrigin ?? false),
    containsMeat: this.fb.control(this.data.ingredient?.containsMeat ?? false)
  });

  private catText = signal(this.form.controls.category.value);
  filteredCategories = computed(() => {
    const t = this.catText().toLowerCase();
    return this.data.categories.filter((c) => c.toLowerCase().includes(t)).slice(0, 20);
  });

  constructor() {
    this.form.controls.category.valueChanges.subscribe((v) => this.catText.set(v));
    // carnea implică origine animală
    this.form.controls.containsMeat.valueChanges.subscribe((v) => { if (v) this.form.controls.isAnimalOrigin.setValue(true); });
  }

  setParent(i: IngredientDto) {
    this.form.controls.parentId.setValue(i.id);
    this.parentName.set(i.name);
  }

  clearParent() {
    this.form.controls.parentId.setValue(null);
    this.parentName.set(null);
  }

  async save() {
    this.form.markAllAsTouched();
    if (this.form.invalid) return;
    this.saving.set(true);
    this.error.set(null);
    const v = this.form.getRawValue();
    const body = {
      name: v.name.trim(), category: v.category.trim(), parentId: v.parentId,
      isBasic: v.isBasic, isAnimalOrigin: v.isAnimalOrigin, containsMeat: v.containsMeat,
      synonyms: v.synonyms.split(',').map((s) => s.trim()).filter(Boolean), allergenIds: v.allergenIds
    };
    try {
      const id = this.data.ingredient?.id;
      const saved = id
        ? await this.api.invoke(apiAdminIngredientsIdPut, { id, body })
        : await this.api.invoke(apiAdminIngredientsPost, { body });
      this.ref.close(saved);
    } catch (e) {
      const err = parseError(e);
      const rest = applyServerErrors(this.form, err.fieldErrors);
      this.error.set(rest.length ? rest.join(' ') : Object.keys(err.fieldErrors).length ? null : err.message);
    } finally {
      this.saving.set(false);
    }
  }
}
