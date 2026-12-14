import { Component, inject, signal } from '@angular/core';
import { AuthStore } from '../../core/auth.store';
import { MetaStore } from '../../core/meta.store';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { Api } from '../../api/api';
import { apiCollectionsIdPut, apiCollectionsPost } from '../../api/functions';
import { CollectionDto } from '../../api/models';
import { V } from '../../core/validators';
import { applyServerErrors, parseError } from '../../core/errors';
import { errorOf } from '../../shared/field-error';
import { CountPipe } from '../../shared/count.pipe';

export interface CollectionDialogData {
  collection?: { id: number; name: string; isPublic: boolean };
  canPublic: boolean;
}

/** Creare / redenumire colecție (cu opțiunea „publică” de la nivelul Bucătar). */
@Component({
  selector: 'app-collection-dialog',
  imports: [ReactiveFormsModule, MatDialogModule, MatButtonModule, MatFormFieldModule, MatInputModule, MatSlideToggleModule, CountPipe],
  template: `
    <h2 mat-dialog-title>{{ data.collection ? 'Editează colecția' : 'Colecție nouă' }}</h2>
    <form [formGroup]="form" (ngSubmit)="save()" novalidate>
      <mat-dialog-content>
        @if (error()) { <div class="form-error">{{ error() }}</div> }
        <mat-form-field>
          <mat-label>Numele colecției</mat-label>
          <input matInput formControlName="name" maxlength="60" cdkFocusInitial data-test="collection-name">
          @if (err('name'); as e) { <mat-error>{{ e }}</mat-error> }
        </mat-form-field>
        <mat-slide-toggle formControlName="isPublic" data-test="collection-public">Colecție publică</mat-slide-toggle>
        <p class="muted small">
          @if (data.canPublic) { Colecțiile publice apar pe profilul tău și pot fi văzute de oricine. }
          @else if (!auth.simpleMode() && meta.publicCollectionsLevel(); as l) { Colecțiile publice se deblochează de la nivelul {{ l.name }} ({{ l.threshold | count:'punct':'puncte' }}). }
        </p>
        @if (err('isPublic'); as e) { <div class="field-error">{{ e }}</div> }
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close>Renunță</button>
        <button mat-flat-button type="submit" [disabled]="saving()" data-test="collection-save">Salvează</button>
      </mat-dialog-actions>
    </form>
  `
})
export class CollectionDialog {
  meta = inject(MetaStore);
  auth = inject(AuthStore);
  private metaLoad = this.meta.loadMeta().catch(() => undefined);
  data = inject<CollectionDialogData>(MAT_DIALOG_DATA);
  private ref = inject(MatDialogRef<CollectionDialog, CollectionDto>);
  private api = inject(Api);
  private fb = inject(FormBuilder);
  saving = signal(false);
  error = signal<string | null>(null);

  form = this.fb.nonNullable.group({
    name: [this.data.collection?.name ?? '', [V.required('Numele colecției este obligatoriu.'),
      V.maxLength(60, 'Numele poate avea cel mult 60 de caractere.')]],
    isPublic: [{ value: this.data.collection?.isPublic ?? false, disabled: !this.data.canPublic && !this.data.collection?.isPublic }]
  });

  err(n: 'name' | 'isPublic') { return errorOf(this.form.controls[n]); }

  async save() {
    this.error.set(null);
    this.form.markAllAsTouched();
    if (this.form.invalid) return;
    const v = this.form.getRawValue();
    const body = { name: v.name.trim(), isPublic: v.isPublic };
    this.saving.set(true);
    try {
      const id = this.data.collection?.id;
      const r = id
        ? await this.api.invoke(apiCollectionsIdPut, { id, body })
        : await this.api.invoke(apiCollectionsPost, { body });
      this.ref.close(r);
    } catch (e) {
      const pe = parseError(e);
      const rest = applyServerErrors(this.form, pe.fieldErrors);
      if (rest.length || !Object.keys(pe.fieldErrors).length) this.error.set(rest[0] ?? pe.message);
    } finally {
      this.saving.set(false);
    }
  }
}
