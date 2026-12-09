import { Component, ElementRef, inject, input, output, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatAutocompleteModule, MatAutocompleteSelectedEvent } from '@angular/material/autocomplete';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatIconModule } from '@angular/material/icon';
import { Api } from '../api/api';
import { apiIngredientsSuggestGet } from '../api/functions';
import { IngredientDto } from '../api/models';

/**
 * Câmp cu autocompletare din dicționarul de ingrediente (tolerant la diacritice și sinonime:
 * „rosii” sau „tomate” → roșii). Emite ingredientul ales; opțional permite text liber.
 */
@Component({
  selector: 'app-ingredient-picker',
  imports: [FormsModule, MatAutocompleteModule, MatFormFieldModule, MatInputModule, MatIconModule],
  template: `
    <mat-form-field appearance="outline" class="full" subscriptSizing="dynamic">
      <mat-label>{{ label() }}</mat-label>
      <mat-icon matPrefix>search</mat-icon>
      <input #box matInput [(ngModel)]="text" (ngModelChange)="onType($event)" [matAutocomplete]="auto"
             (keydown.enter)="enter($event)" [attr.data-test]="testId()" autocomplete="off">
      <mat-autocomplete #auto="matAutocomplete" (optionSelected)="pick($event)" [autoActiveFirstOption]="true">
        @for (o of options(); track o.id) {
          <mat-option [value]="o" [disabled]="exclude().includes(o.id)" [attr.data-test]="'opt-' + o.name">
            {{ o.name }} <span class="muted small">· {{ o.category }}</span>
            @if (exclude().includes(o.id)) { <span class="muted small"> (adăugat)</span> }
          </mat-option>
        }
        @if (allowFreeText() && text.trim().length >= 2 && !exactMatch()) {
          <mat-option [value]="freeValue()" data-test="opt-free">Adaugă „{{ text.trim() }}” ca text liber</mat-option>
        }
        @if (!allowFreeText() && text.trim().length >= 2 && options().length === 0 && !loading()) {
          <mat-option disabled>Niciun ingredient găsit</mat-option>
        }
      </mat-autocomplete>
      @if (hint()) { <mat-hint>{{ hint() }}</mat-hint> }
    </mat-form-field>
  `
})
export class IngredientPicker {
  label = input('Adaugă un ingredient');
  hint = input<string | null>(null);
  exclude = input<number[]>([]);
  allowFreeText = input(false);
  testId = input('ingredient-input');
  picked = output<IngredientDto>();
  freeText = output<string>();

  private api = inject(Api);
  private box = viewChild<ElementRef<HTMLInputElement>>('box');
  text = '';
  options = signal<IngredientDto[]>([]);
  loading = signal(false);
  private seq = 0;
  private timer?: ReturnType<typeof setTimeout>;

  onType(v: unknown) {
    if (typeof v !== 'string') return;
    clearTimeout(this.timer);
    const q = v.trim();
    if (q.length < 1) { this.options.set([]); return; }
    this.timer = setTimeout(async () => {
      const my = ++this.seq;
      this.loading.set(true);
      try {
        const r = await this.api.invoke(apiIngredientsSuggestGet, { q, take: 10 });
        if (my === this.seq) this.options.set(r);
      } finally {
        if (my === this.seq) this.loading.set(false);
      }
    }, 150);
  }

  exactMatch() {
    const t = this.text.trim().toLowerCase();
    return this.options().some((o) => o.name.toLowerCase() === t);
  }

  freeValue() { return { free: this.text.trim() }; }

  pick(e: MatAutocompleteSelectedEvent) {
    const v = e.option.value;
    if (v && typeof v === 'object' && 'free' in v) this.freeText.emit(v.free as string);
    else this.picked.emit(v as IngredientDto);
    this.reset();
  }

  enter(ev: Event) {
    // Enter fără opțiune activă: dacă există o singură potrivire exactă, o alegem.
    const t = this.text.trim().toLowerCase();
    const exact = this.options().find((o) => o.name.toLowerCase() === t);
    if (exact && !this.exclude().includes(exact.id)) {
      ev.preventDefault();
      this.picked.emit(exact);
      this.reset();
    }
  }

  private reset() {
    this.text = '';
    this.options.set([]);
    const el = this.box()?.nativeElement;
    if (el) { el.value = ''; setTimeout(() => el.focus()); }
  }
}
