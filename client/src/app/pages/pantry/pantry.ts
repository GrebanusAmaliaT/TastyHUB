import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { IngredientDto } from '../../api/models';
import { AuthStore } from '../../core/auth.store';
import { PantryStore } from '../../core/pantry.store';
import { MetaStore } from '../../core/meta.store';
import { ShoppingStore } from '../../core/shopping.store';
import { Ui } from '../../core/ui.service';
import { IngredientPicker } from '../../shared/ingredient-picker';

const QUICK = ['ouă', 'lapte', 'făină', 'unt', 'ceapă', 'usturoi', 'roșii', 'cartofi', 'morcovi', 'telemea', 'cașcaval',
  'piept de pui', 'orez', 'paste', 'smântână', 'iaurt', 'ardei gras', 'dovlecei', 'lămâie', 'pătrunjel'];

/** E6 Cămara: ingredientele pe care le am (Vizitator: temporar pe dispozitiv; Bucătar: în cont) + lista de cumpărături. */
@Component({
  selector: 'app-pantry',
  imports: [RouterLink, MatButtonModule, MatIconModule, MatCheckboxModule, IngredientPicker],
  template: `
    <div class="page narrow">
      <h1>Cămara mea</h1>
      @if (!auth.isLoggedIn()) {
        <div class="info-box" data-test="visitor-pantry">
          Cămara ta este salvată temporar pe acest dispozitiv.
          <a routerLink="/autentificare" [queryParams]="{ tab: 'inregistrare', returnUrl: '/camara' }">Creează un cont</a> ca s-o păstrezi — ingredientele se mută automat în cont.
        </div>
      }

      <div class="panel">
        <app-ingredient-picker label="Adaugă un ingredient în cămară" [exclude]="pantry.ids()" (picked)="add($event)"
                               hint="Poți scrie și fără diacritice sau cu sinonime (ex.: „tomate”)." testId="pantry-input" />
        <div class="quick">
          <span class="muted small">Adăugare rapidă:</span>
          @for (q of quick(); track q.id) {
            <button mat-stroked-button class="q" (click)="add(q)" [attr.data-test]="'quick-' + q.name">+ {{ q.name }}</button>
          }
        </div>
      </div>

      <div class="panel">
        <div class="row">
          <h2>Ce am în cămară ({{ pantry.count() }})</h2>
          <span class="spacer"></span>
          @if (pantry.count()) {
            <button mat-button (click)="clear()" data-test="pantry-clear">Golește cămara</button>
          }
        </div>
        @for (g of groups(); track g.category) {
          <div class="group">
            <div class="cat muted small">{{ g.category }}</div>
            <div class="chip-list">
              @for (i of g.items; track i.id) {
                <span class="item" data-test="pantry-item">{{ i.name }}
                  <button mat-icon-button (click)="pantry.remove(i.id)" [attr.aria-label]="'Scoate ' + i.name"><mat-icon>close</mat-icon></button>
                </span>
              }
            </div>
          </div>
        } @empty {
          <div class="empty"><mat-icon>kitchen</mat-icon><p>Cămara e goală. Adaugă ingredientele pe care le ai acasă.</p></div>
        }
        @if (basics().length) {
          <p class="muted small">Mereu disponibile (ingrediente de bază): {{ basics().join(', ') }}.</p>
        }
        <a mat-flat-button class="big full-btn" routerLink="/cauta" [disabled]="!pantry.count()" data-test="pantry-search">
          <mat-icon>restaurant_menu</mat-icon> Ce pot găti cu ce am?</a>
      </div>

      <div class="panel" id="cumparaturi">
        <div class="row">
          <h2>Lista de cumpărături ({{ shopping.items().length }})</h2>
          <span class="spacer"></span>
          @if (shopping.items().length) { <button mat-button (click)="copy()"><mat-icon>content_copy</mat-icon> Copiază</button> }
        </div>
        @for (s of shopping.items(); track s.key) {
          <div class="shop-row">
            <mat-checkbox [checked]="s.done" (change)="shopping.toggle(s.key)">
              <span [class.done]="s.done">{{ s.name }}</span> <span class="muted small">{{ s.amount }} · {{ s.recipe }}</span>
            </mat-checkbox>
            <span class="spacer"></span>
            <button mat-icon-button (click)="shopping.remove(s.key)" aria-label="Șterge din listă"><mat-icon>delete</mat-icon></button>
          </div>
        } @empty {
          <p class="muted">Lista e goală. Din pagina unei rețete poți adăuga ingredientele care îți lipsesc.</p>
        }
        @if (doneCount()) {
          <button mat-stroked-button (click)="boughtToPantry()" data-test="bought-to-pantry">
            <mat-icon>move_to_inbox</mat-icon> Am cumpărat {{ doneCount() }} — mută-le în cămară</button>
        }
      </div>
    </div>
  `,
  styles: `
    .quick { display: flex; flex-wrap: wrap; gap: 6px; align-items: center; margin-top: 12px; }
    .q { min-height: 36px; }
    .group { margin: 10px 0; }
    .cat { margin-bottom: 4px; text-transform: uppercase; letter-spacing: .04em; }
    .item { display: inline-flex; align-items: center; background: #f4e7e1; border-radius: 999px; padding-left: 12px; }
    .item button { transform: scale(.8); }
    .full-btn { width: 100%; margin-top: 12px; }
    .shop-row { display: flex; align-items: center; border-bottom: 1px solid #f0e6e0; }
    .done { text-decoration: line-through; color: var(--th-muted); }
  `
})
export class PantryPage {
  auth = inject(AuthStore);
  pantry = inject(PantryStore);
  shopping = inject(ShoppingStore);
  private meta = inject(MetaStore);
  private ui = inject(Ui);
  private all = signal<IngredientDto[]>([]);

  constructor() {
    void this.meta.loadMeta();
    void this.meta.loadIngredients().then((l) => this.all.set(l));
  }

  private byId = computed(() => new Map(this.all().map((i) => [i.id, i])));
  groups = computed(() => {
    const map = new Map<string, IngredientDto[]>();
    for (const id of this.pantry.ids()) {
      const i = this.byId().get(id);
      if (!i) continue;
      map.set(i.category, [...(map.get(i.category) ?? []), i]);
    }
    return [...map.entries()].sort((a, b) => a[0].localeCompare(b[0], 'ro'))
      .map(([category, items]) => ({ category, items: items.sort((a, b) => a.name.localeCompare(b.name, 'ro')) }));
  });
  basics = computed(() => this.all().filter((i) => i.isBasic).map((i) => i.name));
  quick = computed(() => {
    const have = new Set(this.pantry.ids());
    const byName = new Map(this.all().map((i) => [i.name.toLowerCase(), i]));
    return QUICK.map((n) => byName.get(n)).filter((i): i is IngredientDto => !!i && !have.has(i.id)).slice(0, 12);
  });
  doneCount = computed(() => this.shopping.items().filter((i) => i.done).length);

  add(i: IngredientDto) {
    void this.pantry.add(i.id).catch((e) => this.ui.error(e));
  }

  async clear() {
    if (await this.ui.confirm({ title: 'Golești cămara?', message: 'Toate ingredientele vor fi scoase din cămară.', confirm: 'Golește', danger: true })) {
      await this.pantry.clear();
    }
  }

  async boughtToPantry() {
    const done = this.shopping.items().filter((i) => i.done);
    const ids = done.map((d) => d.ingredientId).filter((x): x is number => typeof x === 'number');
    await this.pantry.replace([...this.pantry.ids(), ...ids]);
    this.shopping.clearDone();
    this.ui.ok(`Am mutat ${ids.length} ${ids.length === 1 ? 'ingredient' : 'ingrediente'} în cămară.`);
  }

  async copy() {
    try { await navigator.clipboard.writeText(this.shopping.asText()); this.ui.ok('Lista a fost copiată.'); }
    catch { this.ui.error('Nu am putut copia lista.'); }
  }
}
