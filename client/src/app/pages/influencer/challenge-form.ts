import { Component, computed, inject, output, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, ValidatorFn } from '@angular/forms';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { Api } from '../../api/api';
import { apiChallengesPost } from '../../api/functions';
import { ChallengeDto } from '../../api/models';
import { applyServerErrors, parseError } from '../../core/errors';
import { MetaStore } from '../../core/meta.store';
import { V } from '../../core/validators';
import { errorOf } from '../../shared/field-error';
import { RULE_TYPES } from '../challenges/challenge-common';

/** Validatorii valorii regulii, identici cu ChallengeInputValidator de pe server. */
function ruleValueValidator(type: string): ValidatorFn | null {
  switch (type) {
    case 'MaxMainIngredients': return V.range(1, 30, 'Numărul maxim de ingrediente trebuie să fie între 1 și 30.');
    case 'MaxMinutes': return V.range(5, 600, 'Timpul maxim trebuie să fie între 5 și 600 de minute.');
    case 'Category': return V.required('Alege categoria.');
    default: return null;
  }
}

/** Formularul „Provocare nouă” din Panoul Influencer. */
@Component({
  selector: 'app-challenge-form',
  imports: [ReactiveFormsModule, MatFormFieldModule, MatInputModule, MatSelectModule, MatButtonModule, MatIconModule, MatDatepickerModule],
  template: `
    <form [formGroup]="form" (ngSubmit)="submit()" class="stack" novalidate data-test="challenge-form">
      @if (formError()) { <div class="form-error" role="alert">{{ formError() }}</div> }
      <mat-form-field>
        <mat-label>Tema provocării</mat-label>
        <input matInput formControlName="title" maxlength="100" placeholder="ex. Cină în mai puțin de 30 de minute" data-test="cf-title">
        @if (err('title'); as m) { <mat-error>{{ m }}</mat-error> }
      </mat-form-field>
      <mat-form-field>
        <mat-label>Descriere (opțional)</mat-label>
        <textarea matInput formControlName="description" rows="3" maxlength="1000" data-test="cf-description"></textarea>
        <mat-hint align="end">{{ form.controls.description.value?.length ?? 0 }}/1000</mat-hint>
        @if (err('description'); as m) { <mat-error>{{ m }}</mat-error> }
      </mat-form-field>
      <mat-form-field>
        <mat-label>Regula</mat-label>
        <mat-select formControlName="ruleType" data-test="cf-rule-type">
          @for (r of ruleTypes; track r.value) {
            <mat-option [value]="r.value" [attr.data-test]="'cf-rule-' + r.value"><mat-icon>{{ r.icon }}</mat-icon> {{ r.label }}</mat-option>
          }
        </mat-select>
        @if (err('ruleType'); as m) { <mat-error>{{ m }}</mat-error> }
      </mat-form-field>
      @switch (ruleType()) {
        @case ('MaxMinutes') {
          <mat-form-field>
            <mat-label>Timp maxim (minute)</mat-label>
            <input matInput type="number" inputmode="numeric" min="5" max="600" formControlName="ruleValue" data-test="cf-rule-value">
            @if (err('ruleValue'); as m) { <mat-error>{{ m }}</mat-error> }
          </mat-form-field>
        }
        @case ('MaxMainIngredients') {
          <mat-form-field>
            <mat-label>Număr maxim de ingrediente principale</mat-label>
            <input matInput type="number" inputmode="numeric" min="1" max="30" formControlName="ruleValue" data-test="cf-rule-value">
            @if (err('ruleValue'); as m) { <mat-error>{{ m }}</mat-error> }
          </mat-form-field>
        }
        @case ('Category') {
          <mat-form-field>
            <mat-label>Categoria</mat-label>
            <mat-select formControlName="ruleValue" data-test="cf-rule-value">
              @for (c of categories(); track c.id) { <mat-option [value]="'' + c.id">{{ c.name }}</mat-option> }
            </mat-select>
            @if (err('ruleValue'); as m) { <mat-error>{{ m }}</mat-error> }
          </mat-form-field>
        }
      }
      <div class="two">
        <mat-form-field>
          <mat-label>Data de început</mat-label>
          <input matInput [matDatepicker]="picker" formControlName="startsAt" [min]="today" placeholder="Acum" data-test="cf-start">
          <mat-datepicker-toggle matIconSuffix [for]="picker"></mat-datepicker-toggle>
          <mat-datepicker #picker></mat-datepicker>
          <mat-hint>Lasă gol ca să înceapă imediat</mat-hint>
        </mat-form-field>
        <mat-form-field>
          <mat-label>Durata (zile)</mat-label>
          <input matInput type="number" inputmode="numeric" min="1" max="30" formControlName="durationDays" data-test="cf-duration">
          @if (err('durationDays'); as m) { <mat-error>{{ m }}</mat-error> }
        </mat-form-field>
      </div>
      <div class="row">
        <span class="spacer"></span>
        <button mat-flat-button class="big" type="submit" [disabled]="saving()" data-test="cf-submit">
          <mat-icon>rocket_launch</mat-icon> Publică provocarea
        </button>
      </div>
    </form>
  `,
  styles: `
    @use 'breakpoints' as bp;.two { display: grid; grid-template-columns: 1fr; gap: 0 12px; } @include bp.tablet-up { .two { grid-template-columns: 1fr 1fr; } }`
})
export class ChallengeForm {
  created = output<ChallengeDto>();
  private api = inject(Api);
  private fb = inject(FormBuilder);
  private meta = inject(MetaStore);
  ruleTypes = RULE_TYPES;
  today = new Date(new Date().setHours(0, 0, 0, 0));
  categories = computed(() => this.meta.meta()?.categories ?? []);
  saving = signal(false);
  formError = signal<string | null>(null);

  form = this.fb.group({
    title: ['', [V.required('Tema provocării este obligatorie.'),
      V.length(5, 100, 'Tema trebuie să aibă cel puțin 5 caractere.', 'Tema poate avea cel mult 100 de caractere.')]],
    description: ['', V.maxLength(1000, 'Descrierea poate avea cel mult 1000 de caractere.')],
    ruleType: ['MaxMinutes', V.required('Alege o regulă.')],
    ruleValue: ['30' as string | null, ruleValueValidator('MaxMinutes')],
    startsAt: [null as Date | null],
    durationDays: [7 as number | null, V.range(1, 30, 'Durata trebuie să fie între 1 și 30 de zile.')]
  });
  ruleType = toSignal(this.form.controls.ruleType.valueChanges, { initialValue: 'MaxMinutes' });

  constructor() {
    void this.meta.loadMeta().catch(() => undefined);
    this.form.controls.ruleType.valueChanges.subscribe((t) => {
      const c = this.form.controls.ruleValue;
      c.setValue(t === 'MaxMinutes' ? '30' : t === 'MaxMainIngredients' ? '5' : null);
      const v = ruleValueValidator(t ?? '');
      c.setValidators(v ? [v] : []);
      c.updateValueAndValidity();
    });
  }

  err(name: string) {
    const c = this.form.get(name);
    return c && (c.touched || c.dirty) ? errorOf(c) : null;
  }

  async submit() {
    this.formError.set(null);
    this.form.markAllAsTouched();
    if (this.form.invalid) return;
    const v = this.form.getRawValue();
    let startsAt: string | null = null;
    if (v.startsAt) {
      const d = new Date(v.startsAt);
      if (d.getTime() > Date.now()) { d.setHours(9, 0, 0, 0); startsAt = d.toISOString(); }
      else if (d.toDateString() !== new Date().toDateString()) startsAt = d.toISOString();
    }
    this.saving.set(true);
    try {
      const c = await this.api.invoke(apiChallengesPost, {
        body: {
          title: v.title!.trim(), description: v.description?.trim() || null, ruleType: v.ruleType!,
          ruleValue: v.ruleValue != null && v.ruleValue !== '' ? String(v.ruleValue) : null,
          startsAt, durationDays: v.durationDays, endsAt: null
        }
      });
      this.form.reset({ title: '', description: '', ruleType: 'MaxMinutes', ruleValue: '30', startsAt: null, durationDays: 7 });
      this.created.emit(c);
    } catch (e) {
      const err = parseError(e);
      const rest = applyServerErrors(this.form, err.fieldErrors);
      this.formError.set(rest.length || !Object.keys(err.fieldErrors).length ? (rest[0] ?? err.message) : null);
    } finally {
      this.saving.set(false);
    }
  }
}
