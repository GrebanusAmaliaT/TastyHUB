import { Component, OnInit, inject, output, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Api } from '../../api/api';
import { apiAdminFreeTextIngredientsGet, apiAdminFreeTextIngredientsMapPost } from '../../api/functions';
import { FreeTextIngredientDto, IngredientDto } from '../../api/models';
import { Ui } from '../../core/ui.service';
import { IngredientPicker } from '../../shared/ingredient-picker';

@Component({
  selector: 'app-admin-free-text',
  imports: [RouterLink, MatButtonModule, MatIconModule, MatProgressSpinnerModule, IngredientPicker],
  styleUrl: './admin.scss',
  template: `
    <p class="muted small">
      Ingredientele scrise liber la publicare nu contează la căutarea după cămară. Asociază-le cu un ingredient din dicționar
      (dacă lipsește, adaugă-l întâi în tabul „Ingrediente”).
    </p>
    @if (loading()) {
      <div class="center"><mat-spinner diameter="36"></mat-spinner></div>
    } @else {
      <div class="list">
        @for (f of items(); track f.name) {
          <div class="item" [attr.data-test]="'free-text-' + f.name">
            <div class="item-head">
              <div class="item-title">„{{ f.name }}”</div>
              <span class="tag gold">{{ f.occurrences }} {{ f.occurrences === 1 ? 'apariție' : 'apariții' }}</span>
            </div>
            <div class="small">În rețetele:
              @for (id of f.recipeIds; track id) { <a [routerLink]="'/reteta/' + id">#{{ id }}</a>{{ $last ? '' : ', ' }} }
            </div>
            @if (target()[f.name]; as t) {
              <div class="item-actions">
                <span>→ <strong>{{ t.name }}</strong></span>
                <button mat-flat-button (click)="map(f, t)" [disabled]="busy()" data-test="free-text-map">Asociază</button>
                <button mat-button (click)="setTarget(f.name, null)">Alege altul</button>
              </div>
            } @else {
              <app-ingredient-picker label="Asociază cu ingredientul din dicționar" [testId]="'free-text-picker'"
                (picked)="setTarget(f.name, $event)" />
            }
          </div>
        } @empty {
          <div class="empty"><mat-icon>task_alt</mat-icon><p>Toate ingredientele sunt asociate cu dicționarul.</p></div>
        }
      </div>
    }
  `
})
export class AdminFreeText implements OnInit {
  private api = inject(Api);
  private ui = inject(Ui);
  changed = output<void>();
  items = signal<FreeTextIngredientDto[]>([]);
  target = signal<Record<string, IngredientDto | null>>({});
  loading = signal(true);
  busy = signal(false);

  ngOnInit() { void this.load(); }

  async load() {
    this.loading.set(true);
    try {
      this.items.set(await this.api.invoke(apiAdminFreeTextIngredientsGet));
    } catch (e) {
      this.ui.error(e);
    } finally {
      this.loading.set(false);
    }
  }

  setTarget(name: string, i: IngredientDto | null) { this.target.update((t) => ({ ...t, [name]: i })); }

  async map(f: FreeTextIngredientDto, i: IngredientDto) {
    this.busy.set(true);
    try {
      await this.api.invoke(apiAdminFreeTextIngredientsMapPost, { body: { freeTextName: f.name, ingredientId: i.id } });
      this.ui.ok(`„${f.name}” a fost asociat cu „${i.name}”.`);
      this.changed.emit();
      await this.load();
    } catch (e) {
      this.ui.error(e);
    } finally {
      this.busy.set(false);
    }
  }
}
