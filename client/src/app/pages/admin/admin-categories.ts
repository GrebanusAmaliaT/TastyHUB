import { Component, OnInit, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { Api } from '../../api/api';
import { apiAdminCategoriesIdDelete, apiAdminCategoriesIdPut, apiAdminCategoriesPost, apiMetaGet } from '../../api/functions';
import { CategoryDto } from '../../api/models';
import { parseError } from '../../core/errors';
import { MetaStore } from '../../core/meta.store';
import { Ui } from '../../core/ui.service';
import { V } from '../../core/validators';
import { errorOf } from '../../shared/field-error';

const nameValidators = [V.required('Numele categoriei este obligatoriu.'), V.maxLength(60, 'Numele poate avea cel mult 60 de caractere.')];

@Component({
  selector: 'app-admin-categories',
  imports: [ReactiveFormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule],
  styleUrl: './admin.scss',
  template: `
    <form class="toolbar" (ngSubmit)="create()">
      <mat-form-field>
        <mat-label>Categorie nouă</mat-label>
        <input matInput [formControl]="newName" maxlength="60" data-test="category-new-name">
        <mat-error>{{ errorOf(newName) }}</mat-error>
      </mat-form-field>
      <button mat-flat-button class="big" type="submit" [disabled]="busy()" data-test="category-add"><mat-icon>add</mat-icon> Adaugă</button>
    </form>
    <div class="list">
      @for (c of categories(); track c.id) {
        <div class="item" [attr.data-test]="'category-' + c.id">
          @if (editing() === c.id) {
            <form class="toolbar" (ngSubmit)="saveEdit(c)">
              <mat-form-field subscriptSizing="dynamic">
                <mat-label>Nume categorie</mat-label>
                <input matInput [formControl]="editName" maxlength="60">
                <mat-error>{{ errorOf(editName) }}</mat-error>
              </mat-form-field>
              <button mat-flat-button type="submit" [disabled]="busy()">Salvează</button>
              <button mat-button type="button" (click)="editing.set(null)">Renunță</button>
            </form>
          } @else {
            <div class="item-head">
              <div class="item-title">{{ c.name }}</div>
              <button mat-icon-button (click)="startEdit(c)" [attr.aria-label]="'Redenumește ' + c.name"><mat-icon>edit</mat-icon></button>
              <button mat-icon-button class="danger" (click)="remove(c)" [attr.aria-label]="'Șterge ' + c.name"><mat-icon>delete</mat-icon></button>
            </div>
          }
        </div>
      }
    </div>
  `
})
export class AdminCategories implements OnInit {
  private api = inject(Api);
  private ui = inject(Ui);
  private meta = inject(MetaStore);
  errorOf = errorOf;
  categories = signal<CategoryDto[]>([]);
  editing = signal<number | null>(null);
  busy = signal(false);
  newName = new FormControl('', { nonNullable: true, validators: nameValidators });
  editName = new FormControl('', { nonNullable: true, validators: nameValidators });

  ngOnInit() { void this.reload(); }

  /** Reîncarcă metadatele (și le actualizează în MetaStore pentru restul aplicației). */
  private async reload() {
    try {
      const m = await this.api.invoke(apiMetaGet);
      this.meta.meta.set(m);
      this.categories.set(m.categories);
    } catch (e) {
      this.ui.error(e);
    }
  }

  async create() {
    this.newName.markAsTouched();
    if (this.newName.invalid) return;
    this.busy.set(true);
    try {
      await this.api.invoke(apiAdminCategoriesPost, { body: { name: this.newName.value.trim() } });
      this.ui.ok('Categoria a fost adăugată.');
      this.newName.reset();
      await this.reload();
    } catch (e) {
      this.showError(e, this.newName);
    } finally {
      this.busy.set(false);
    }
  }

  startEdit(c: CategoryDto) {
    this.editName.setValue(c.name);
    this.editing.set(c.id);
  }

  async saveEdit(c: CategoryDto) {
    this.editName.markAsTouched();
    if (this.editName.invalid) return;
    this.busy.set(true);
    try {
      await this.api.invoke(apiAdminCategoriesIdPut, { id: c.id, body: { name: this.editName.value.trim() } });
      this.ui.ok('Categoria a fost redenumită.');
      this.editing.set(null);
      await this.reload();
    } catch (e) {
      this.showError(e, this.editName);
    } finally {
      this.busy.set(false);
    }
  }

  async remove(c: CategoryDto) {
    const ok = await this.ui.confirm({
      title: 'Ștergi categoria?', message: `„${c.name}” va fi ștearsă. Nu se poate șterge o categorie care are rețete.`,
      confirm: 'Șterge', danger: true
    });
    if (!ok) return;
    try {
      await this.api.invoke(apiAdminCategoriesIdDelete, { id: c.id });
      this.ui.ok('Categoria a fost ștearsă.');
      await this.reload();
    } catch (e) {
      this.ui.error(e);
    }
  }

  private showError(e: unknown, ctrl: FormControl<string>) {
    const err = parseError(e);
    const msg = err.fieldErrors['name']?.[0];
    if (msg) { ctrl.setErrors({ server: msg }); ctrl.markAsTouched(); } else this.ui.error(err.message);
  }
}
