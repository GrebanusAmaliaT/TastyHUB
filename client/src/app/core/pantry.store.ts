import { Injectable, computed, effect, inject, signal } from '@angular/core';
import { Api } from '../api/api';
import { apiPantryGet, apiPantryIngredientIdDelete, apiPantryIngredientIdPost, apiPantryMergePost, apiPantryPut } from '../api/functions';
import { AuthStore } from './auth.store';

const LOCAL_KEY = 'tastyhub.pantry';

/**
 * Cămara: pentru Bucătar se păstrează pe server; pentru Vizitator este o cămară temporară
 * în localStorage, care se mută în cont la înregistrare/autentificare.
 */
@Injectable({ providedIn: 'root' })
export class PantryStore {
  private api = inject(Api);
  private auth = inject(AuthStore);

  readonly ids = signal<number[]>(readLocal());
  readonly count = computed(() => this.ids().length);
  readonly loaded = signal(false);
  private lastUser: number | null | undefined = undefined;

  constructor() {
    effect(() => {
      const u = this.auth.user();
      const uid = u?.id ?? null;
      if (uid === this.lastUser) return;
      this.lastUser = uid;
      void this.sync();
    });
  }

  has(id: number) { return this.ids().includes(id); }

  /** La autentificare: mută cămara temporară în cont, apoi încarcă cămara de pe server. */
  async sync() {
    if (!this.auth.isLoggedIn()) {
      this.ids.set(readLocal());
      this.loaded.set(true);
      return;
    }
    try {
      const local = readLocal();
      const p = local.length
        ? await this.api.invoke(apiPantryMergePost, { body: { ingredientIds: local } })
        : await this.api.invoke(apiPantryGet);
      if (local.length) localStorage.removeItem(LOCAL_KEY);
      this.ids.set(p.items.map((i) => i.id));
    } catch {
      /* rămâne ce aveam */
    }
    this.loaded.set(true);
  }

  async add(id: number) {
    if (this.has(id)) return;
    this.ids.update((l) => [...l, id]);
    if (this.auth.isLoggedIn()) await this.api.invoke(apiPantryIngredientIdPost, { ingredientId: id });
    else this.saveLocal();
  }

  async remove(id: number) {
    this.ids.update((l) => l.filter((x) => x !== id));
    if (this.auth.isLoggedIn()) await this.api.invoke(apiPantryIngredientIdDelete, { ingredientId: id });
    else this.saveLocal();
  }

  async replace(ids: number[]) {
    const unique = [...new Set(ids)];
    this.ids.set(unique);
    if (this.auth.isLoggedIn()) await this.api.invoke(apiPantryPut, { body: { ingredientIds: unique } });
    else this.saveLocal();
  }

  async clear() { await this.replace([]); }

  /** Cămara temporară (pentru înregistrare). */
  localIds() { return readLocal(); }

  private saveLocal() { localStorage.setItem(LOCAL_KEY, JSON.stringify(this.ids())); }
}

function readLocal(): number[] {
  try {
    const v = JSON.parse(localStorage.getItem(LOCAL_KEY) ?? '[]');
    return Array.isArray(v) ? v.filter((x) => typeof x === 'number') : [];
  } catch {
    return [];
  }
}
