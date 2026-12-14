import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatChipsModule } from '@angular/material/chips';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatSliderModule } from '@angular/material/slider';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatExpansionModule } from '@angular/material/expansion';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Api } from '../../api/api';
import { apiSearchGet } from '../../api/functions';
import { IngredientDto, SearchResultDto } from '../../api/models';
import { PantryStore } from '../../core/pantry.store';
import { MetaStore } from '../../core/meta.store';
import { plural } from '../../core/format';
import { Ui } from '../../core/ui.service';
import { RecipeCard } from '../../shared/recipe-card';
import { IngredientPicker } from '../../shared/ingredient-picker';

interface Filters {
  q: string;
  k: number;
  categoryId: number | null;
  maxMinutes: number | null;
  difficulty: number[];
  cost: number[];
  vegetarian: boolean;
  fasting: boolean;
  allergens: number[];
  sort: string;
  page: number;
  /** „Toate rețetele”: căutare fără cămară (cămara salvată rămâne neatinsă). */
  all: boolean;
}

const DEFAULTS: Filters = {
  q: '', k: 2, categoryId: null, maxMinutes: null, difficulty: [], cost: [], vegetarian: false, fasting: false,
  allergens: [], sort: '', page: 1, all: false
};

/** E2 Rezultate: algoritmul de potrivire (3.6) + filtre, sortare, căutare după titlu. */
@Component({
  selector: 'app-search',
  imports: [RouterLink, FormsModule, MatButtonModule, MatIconModule, MatChipsModule, MatFormFieldModule, MatInputModule,
    MatSelectModule, MatSliderModule, MatCheckboxModule, MatButtonToggleModule, MatPaginatorModule, MatExpansionModule,
    MatProgressBarModule, RecipeCard, IngredientPicker],
  templateUrl: './search.html',
  styleUrl: './search.scss'
})
export class SearchPage {
  private api = inject(Api);
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  meta = inject(MetaStore);
  pantry = inject(PantryStore);
  private ui = inject(Ui);

  f = signal<Filters>({ ...DEFAULTS });
  result = signal<SearchResultDto | null>(null);
  loading = signal(false);
  error = signal<string | null>(null);
  filtersOpen = signal(false);
  private names = signal<Record<number, string>>({});
  private seq = 0;

  hasIngredients = computed(() => !this.f().all && this.pantry.ids().length > 0);
  activeFilters = computed(() => {
    const f = this.f();
    return (f.categoryId ? 1 : 0) + (f.maxMinutes ? 1 : 0) + (f.difficulty.length ? 1 : 0) + (f.cost.length ? 1 : 0)
      + (f.vegetarian ? 1 : 0) + (f.fasting ? 1 : 0) + (f.allergens.length ? 1 : 0);
  });
  sorts = computed(() => [
    ...(this.hasIngredients() ? [{ v: 'match', l: 'Potrivire' }] : []),
    { v: 'rating', l: 'Cele mai apreciate' }, { v: 'cooked', l: 'Cele mai gătite' }, { v: 'newest', l: 'Cele mai noi' }, { v: 'time', l: 'Timp de preparare' }
  ]);
  times = [15, 30, 45, 60, 90, 120];
  plural = plural;

  constructor() {
    void this.meta.loadMeta();
    void this.meta.loadIngredients().then((list) => this.names.set(Object.fromEntries(list.map((i) => [i.id, i.name]))));
    const p = this.route.snapshot.queryParamMap;
    const nums = (k: string) => p.getAll(k).map(Number).filter((n) => !isNaN(n));
    this.f.set({
      q: p.get('q') ?? '', k: p.has('k') ? Math.min(5, Math.max(0, Number(p.get('k')) || 0)) : 2,
      categoryId: p.has('cat') ? Number(p.get('cat')) : null, maxMinutes: p.has('max') ? Number(p.get('max')) : null,
      difficulty: nums('dif'), cost: nums('cost'), vegetarian: p.get('veg') === '1', fasting: p.get('post') === '1',
      allergens: nums('alerg'), sort: p.get('sort') ?? '', page: Number(p.get('page')) || 1, all: p.get('toate') === '1'
    });
    effect(() => {
      const f = this.f();
      const ids = this.pantry.ids();
      if (!this.pantry.loaded()) return;
      untracked(() => void this.run(f, ids));
    });
  }

  name(id: number) { return this.names()[id] ?? '…'; }

  set<K extends keyof Filters>(key: K, value: Filters[K]) {
    this.f.update((f) => ({ ...f, [key]: value, page: key === 'page' ? (value as number) : 1 }));
    this.syncUrl();
  }

  toggle(key: 'difficulty' | 'cost', v: number) {
    const cur = this.f()[key];
    this.set(key, cur.includes(v) ? cur.filter((x) => x !== v) : [...cur, v]);
  }

  reset() {
    this.f.update((f) => ({ ...DEFAULTS, q: f.q, k: f.k, sort: f.sort, all: f.all }));
    this.syncUrl();
  }

  addIngredient(i: IngredientDto) {
    this.names.update((n) => ({ ...n, [i.id]: i.name }));
    this.f.update((f) => ({ ...f, page: 1, all: false }));
    this.syncUrl();
    void this.pantry.add(i.id);
  }

  /** „Golește” golește cămara salvată, deci cere confirmare (la fel ca pagina Cămara mea). */
  async clearPantry() {
    if (await this.ui.confirm({ title: 'Golești cămara?', message: 'Toate ingredientele vor fi scoase din cămara ta salvată.', confirm: 'Golește', danger: true })) {
      await this.pantry.clear();
    }
  }

  removeIngredient(id: number) {
    this.f.update((f) => ({ ...f, page: 1 }));
    void this.pantry.remove(id);
  }

  private qTimer?: ReturnType<typeof setTimeout>;
  setQ(v: string) {
    clearTimeout(this.qTimer);
    this.qTimer = setTimeout(() => this.set('q', v), 300);
  }

  onPage(e: PageEvent) {
    this.set('page', e.pageIndex + 1);
    window.scrollTo({ top: 0, behavior: 'smooth' });
  }

  private syncUrl() {
    const f = this.f();
    void this.router.navigate([], {
      relativeTo: this.route, replaceUrl: true,
      queryParams: {
        q: f.q || null, k: f.k !== 2 ? f.k : null, cat: f.categoryId, max: f.maxMinutes,
        dif: f.difficulty.length ? f.difficulty : null, cost: f.cost.length ? f.cost : null,
        veg: f.vegetarian ? 1 : null, post: f.fasting ? 1 : null, alerg: f.allergens.length ? f.allergens : null,
        sort: f.sort || null, page: f.page > 1 ? f.page : null, toate: f.all ? 1 : null
      }
    });
  }

  private async run(f: Filters, ids: number[]) {
    const my = ++this.seq;
    this.loading.set(true);
    this.error.set(null);
    try {
      const r = await this.api.invoke(apiSearchGet, {
        Ingredients: f.all ? [] : ids, K: f.k, Q: f.q || undefined, CategoryId: f.categoryId ?? undefined,
        MaxMinutes: f.maxMinutes ?? undefined, Difficulty: f.difficulty, Cost: f.cost,
        Vegetarian: f.vegetarian || undefined, Fasting: f.fasting || undefined, ExcludeAllergens: f.allergens,
        Sort: f.sort || undefined, Page: f.page
      });
      if (my === this.seq) this.result.set(r);
    } catch {
      if (my === this.seq) this.error.set('Căutarea nu a reușit. Încearcă din nou.');
    } finally {
      if (my === this.seq) this.loading.set(false);
    }
  }
}
